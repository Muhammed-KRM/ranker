using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;

namespace KeremProject1backend.Services
{
    /// <summary>
    /// Anime bilgilerini cache'leyen ve MAL API v2'den toplu olarak çeken servis
    /// </summary>
    public static class AnimeCacheService
    {
        /// <summary>
        /// Birden fazla anime ID'si için cache'den veya API'den bilgileri getirir
        /// </summary>
        public static async Task<Dictionary<int, (string Title, string ImageUrl)>> GetAnimeDetailsBatch(
            List<int> malIds,
            ApplicationContext context,
            IHttpClientFactory httpClientFactory,
            IConfiguration? config = null)
        {
            var result = new Dictionary<int, (string Title, string ImageUrl)>();
            if (malIds == null || !malIds.Any())
                return result;

            // 1. Önce cache'den çek
            var cachedAnimes = await context.AnimeCaches
                .AsNoTracking()
                .Where(a => malIds.Contains(a.MalId))
                .ToDictionaryAsync(a => a.MalId, a => (a.Title, a.ImageUrl));

            // Cache'de bulunanları sonuca ekle
            foreach (var cached in cachedAnimes)
            {
                result[cached.Key] = cached.Value;
            }

            // 2. Cache'de olmayanları bul
            var missingIds = malIds.Where(id => !result.ContainsKey(id)).ToList();
            if (!missingIds.Any())
                return result;

            // 3. Eksik olanları MAL API v2'den paralel olarak çek
            var fetchedAnimes = await FetchAnimeDetailsFromMalApiV2(missingIds, httpClientFactory, config);

            // 4. Çekilen verileri cache'e kaydet ve sonuca ekle
            if (fetchedAnimes.Any())
            {
                var now = DateTime.UtcNow;
                var cacheEntries = fetchedAnimes.Select(kvp => new AnimeCache
                {
                    MalId = kvp.Key,
                    Title = kvp.Value.Title,
                    ImageUrl = kvp.Value.ImageUrl,
                    LastUpdated = now,
                    ExpiresAt = now.AddDays(30) // 30 gün sonra yeniden çekilebilir
                }).ToList();

                // Bulk insert/update (daha verimli)
                var existingCaches = await context.AnimeCaches
                    .Where(a => cacheEntries.Select(e => e.MalId).Contains(a.MalId))
                    .ToDictionaryAsync(a => a.MalId);

                var toAdd = new List<AnimeCache>();
                foreach (var entry in cacheEntries)
                {
                    if (existingCaches.TryGetValue(entry.MalId, out var existing))
                    {
                        // Güncelle
                        existing.Title = entry.Title;
                        existing.ImageUrl = entry.ImageUrl;
                        existing.LastUpdated = entry.LastUpdated;
                        existing.ExpiresAt = entry.ExpiresAt;
                    }
                    else
                    {
                        // Yeni ekle
                        toAdd.Add(entry);
                    }
                }

                if (toAdd.Any())
                {
                    context.AnimeCaches.AddRange(toAdd);
                }

                try
                {
                    await context.SaveChangesAsync();
                }
                catch
                {
                    // Save hatası olursa devam et, cache olmadan da çalışır
                }

                // Sonuca ekle
                foreach (var fetched in fetchedAnimes)
                {
                    result[fetched.Key] = fetched.Value;
                }
            }

            // 5. Hala eksik olanlar için Jikan'a fallback
            var stillMissing = malIds.Where(id => !result.ContainsKey(id)).ToList();
            if (stillMissing.Any())
            {
                var jikanResults = await FetchAnimeDetailsFromJikan(stillMissing, httpClientFactory, context);
                foreach (var jikanResult in jikanResults)
                {
                    result[jikanResult.Key] = jikanResult.Value;
                }
            }

            return result;
        }

        /// <summary>
        /// MAL API v2'den anime detaylarını paralel olarak çeker
        /// </summary>
        private static async Task<Dictionary<int, (string Title, string ImageUrl)>> FetchAnimeDetailsFromMalApiV2(
            List<int> malIds,
            IHttpClientFactory httpClientFactory,
            IConfiguration? config)
        {
            var result = new Dictionary<int, (string Title, string ImageUrl)>();

            // Client ID kontrolü
            var clientId = config?["MalSettings:ClientId"];
            if (string.IsNullOrEmpty(clientId) || clientId == "SENIN_MAL_CLIENT_ID_N")
            {
                // Client ID yoksa Jikan'a fallback yapılabilir ama şimdilik boş döndür
                return result;
            }

            // Paralel istekler için semaphore (rate limit için max 20 eşzamanlı istek - MAL API v2 daha toleranslı)
            var semaphore = new SemaphoreSlim(20, 20);
            var tasks = malIds.Select(async malId =>
            {
                await semaphore.WaitAsync();
                try
                {
                    var client = httpClientFactory.CreateClient();
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("X-MAL-CLIENT-ID", clientId);
                    client.Timeout = TimeSpan.FromSeconds(10);

                    var url = $"https://api.myanimelist.net/v2/anime/{malId}?fields=id,title,main_picture";
                    var response = await client.GetAsync(url);

                    if (response.IsSuccessStatusCode)
                    {
                        var animeData = await response.Content.ReadFromJsonAsync<MalApiV2AnimeNode>();
                        if (animeData != null)
                        {
                            var title = animeData.Title ?? $"Anime {malId}";
                            var imageUrl = animeData.MainPicture?.Medium ?? animeData.MainPicture?.Large ?? string.Empty;
                            return (malId, (Title: title, ImageUrl: imageUrl));
                        }
                    }
                }
                catch
                {
                    // Hata durumunda null döndür
                }
                finally
                {
                    semaphore.Release();
                }
                return (malId, (Title: $"Anime {malId}", ImageUrl: string.Empty));
            });

            var results = await Task.WhenAll(tasks);
            foreach (var (id, details) in results)
            {
                result[id] = details;
            }

            return result;
        }

        /// <summary>
        /// Jikan API'den anime detaylarını paralel olarak çeker (fallback)
        /// </summary>
        private static async Task<Dictionary<int, (string Title, string ImageUrl)>> FetchAnimeDetailsFromJikan(
            List<int> malIds,
            IHttpClientFactory httpClientFactory,
            ApplicationContext context)
        {
            var result = new Dictionary<int, (string Title, string ImageUrl)>();

            // Paralel istekler için semaphore (Jikan rate limit için max 3 eşzamanlı)
            var semaphore = new SemaphoreSlim(3, 3);
            var tasks = malIds.Select(async malId =>
            {
                await semaphore.WaitAsync();
                try
                {
                    var animeDetails = await JikanService.GetAnimeDetails(malId, httpClientFactory);
                    if (animeDetails != null)
                    {
                        var title = animeDetails.Title ?? $"Anime {malId}";
                        var imageUrl = animeDetails.Images?.Jpg?.ImageUrl ?? string.Empty;
                        
                        // Cache'e kaydet
                        try
                        {
                            var existing = await context.AnimeCaches.FirstOrDefaultAsync(a => a.MalId == malId);
                            if (existing != null)
                            {
                                existing.Title = title;
                                existing.ImageUrl = imageUrl;
                                existing.LastUpdated = DateTime.UtcNow;
                            }
                            else
                            {
                                context.AnimeCaches.Add(new AnimeCache
                                {
                                    MalId = malId,
                                    Title = title,
                                    ImageUrl = imageUrl,
                                    LastUpdated = DateTime.UtcNow,
                                    ExpiresAt = DateTime.UtcNow.AddDays(30)
                                });
                            }
                            await context.SaveChangesAsync();
                        }
                        catch
                        {
                            // Cache save hatası ignore et
                        }

                        return (malId, (Title: title, ImageUrl: imageUrl));
                    }
                }
                catch
                {
                    // Hata durumunda placeholder döndür
                }
                finally
                {
                    semaphore.Release();
                }
                return (malId, (Title: $"Anime {malId}", ImageUrl: string.Empty));
            });

            var results = await Task.WhenAll(tasks);
            foreach (var (id, details) in results)
            {
                result[id] = details;
            }

            return result;
        }
    }
}

