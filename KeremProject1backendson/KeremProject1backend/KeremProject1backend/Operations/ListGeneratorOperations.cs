using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace KeremProject1backend.Operations
{
    public static class ListGeneratorOperations
    {
        public static async Task<BaseResponse> GenerateByScore(ClaimsPrincipal session, ApplicationContext context, IHttpClientFactory factory, IConfiguration config)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);
                var user = await context.AppUsers.FindAsync(userId);

                if (user == null)
                    return response.GenerateError(4001, "Kullanıcı bulunamadı.");

                // MAL username kontrolü
                if (string.IsNullOrEmpty(user.MalUsername))
                    return response.GenerateError(4001, "MAL kullanıcı adı bulunamadı. Lütfen önce MAL hesabınızı bağlayın.");

                // 1. Detaylı MAL listesini çek (load.json - tüm bilgiler dahil)
                var advancedListResponse = await MalIntegrationOperations.GetAdvancedAnimeListByUsername(user.MalUsername, factory, status: 2);
                if (advancedListResponse.Errored || advancedListResponse.Response == null)
                    return response.GenerateError(4001, "MAL listesi alınamadı.");

                var advancedList = advancedListResponse.Response as MalAdvancedAnimeListResponse;
                if (advancedList == null || advancedList.Data == null || !advancedList.Data.Any())
                    return response.GenerateError(4001, "MAL listesinde anime bulunamadı.");

                // 2. Puanlara göre filtrele (sadece puan verilmiş animeler)
                var scoredAnimes = advancedList.Data
                    .Where(a => a.Score > 0)
                    .OrderByDescending(a => a.Score)
                    .ToList();

                if (!scoredAnimes.Any())
                    return response.GenerateError(4001, "Puan verilmiş anime bulunamadı.");

                // 3. Yeni Ranked liste oluştur
                var newList = new AnimeList
                {
                    Title = "Puanlarıma Göre Sıralama",
                    Mode = ListMode.Ranked,
                    AppUserId = userId,
                    CreatedAt = DateTime.Now,
                    ModTime = DateTime.Now
                };

                var rankedTier = new Tier
                {
                    Title = "Ranked",
                    Color = "#FFFFFF",
                    Order = 0,
                    Items = new List<RankedItem>()
                };

                // 4. Aynı puandaki animeleri alfabetik sırala ve ekle
                int rank = 1;
                var groupedByScore = scoredAnimes.GroupBy(a => a.Score).OrderByDescending(g => g.Key);

                foreach (var scoreGroup in groupedByScore)
                {
                    var sortedAnimes = scoreGroup.OrderBy(a => a.GetAnimeTitle()).ToList();
                    foreach (var anime in sortedAnimes)
                    {
                        rankedTier.Items.Add(new RankedItem
                        {
                            AnimeMalId = anime.AnimeId,
                            RankInTier = rank++
                        });
                    }
                }

                newList.Tiers.Add(rankedTier);
                await context.AnimeLists.AddAsync(newList);
                await context.SaveChangesAsync();

                response.Response = new { ListId = newList.Id, Title = newList.Title };
                response.SetUserID(userId);
                return response.GenerateSuccess("Puanlarına göre liste başarıyla oluşturuldu.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(4001, $"Beklenmeyen hata: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> GenerateByYear(ClaimsPrincipal session, ApplicationContext context, IHttpClientFactory factory, IConfiguration config)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);
                var user = await context.AppUsers.FindAsync(userId);

                if (user == null)
                    return response.GenerateError(4002, "Kullanıcı bulunamadı.");

                // MAL username kontrolü
                if (string.IsNullOrEmpty(user.MalUsername))
                    return response.GenerateError(4002, "MAL kullanıcı adı bulunamadı. Lütfen önce MAL hesabınızı bağlayın.");

                // 1. Detaylı MAL listesini çek (load.json - tüm bilgiler dahil)
                var advancedListResponse = await MalIntegrationOperations.GetAdvancedAnimeListByUsername(user.MalUsername, factory, status: 2);
                if (advancedListResponse.Errored || advancedListResponse.Response == null)
                    return response.GenerateError(4002, "MAL listesi alınamadı.");

                var advancedList = advancedListResponse.Response as MalAdvancedAnimeListResponse;
                if (advancedList == null || advancedList.Data == null || !advancedList.Data.Any())
                    return response.GenerateError(4002, "MAL listesinde anime bulunamadı.");

                // 2. Yeni Tiered liste oluştur
                var newList = new AnimeList
                {
                    Title = "Yıllara Göre Liste",
                    Mode = ListMode.Tiered,
                    AppUserId = userId,
                    CreatedAt = DateTime.Now,
                    ModTime = DateTime.Now
                };

                // 3. Yıllara göre grupla (anime_start_date_string veya anime_end_date_string'den yıl çıkar)
                var yearGroups = new Dictionary<int, List<MalAdvancedAnimeItem>>();

                foreach (var anime in advancedList.Data)
                {
                    int? year = null;

                    // Önce start date'i dene
                    if (!string.IsNullOrEmpty(anime.AnimeStartDateString))
                    {
                        year = ParseYearFromDateString(anime.AnimeStartDateString);
                    }

                    // Start date yoksa end date'i dene
                    if (!year.HasValue && !string.IsNullOrEmpty(anime.AnimeEndDateString))
                    {
                        year = ParseYearFromDateString(anime.AnimeEndDateString);
                    }

                    if (year.HasValue)
                    {
                        if (!yearGroups.ContainsKey(year.Value))
                            yearGroups[year.Value] = new List<MalAdvancedAnimeItem>();

                        yearGroups[year.Value].Add(anime);
                    }
                }

                if (!yearGroups.Any())
                    return response.GenerateError(4002, "Yıl bilgisi bulunan anime bulunamadı.");

                // 4. Yılları sıralı tier'lara çevir
                int tierOrder = 0;
                foreach (var yearGroup in yearGroups.OrderByDescending(g => g.Key))
                {
                    var tier = new Tier
                    {
                        Title = yearGroup.Key.ToString(),
                        Color = GetColorForYear(yearGroup.Key),
                        Order = tierOrder++,
                        Items = new List<RankedItem>()
                    };

                    // Aynı yıldaki animeleri puana göre sırala (yüksek puan önce)
                    var sortedAnimes = yearGroup.Value
                        .OrderByDescending(a => a.Score)
                        .ThenBy(a => a.GetAnimeTitle())
                        .ToList();

                    int rank = 1;
                    foreach (var anime in sortedAnimes)
                    {
                        tier.Items.Add(new RankedItem
                        {
                            AnimeMalId = anime.AnimeId,
                            RankInTier = rank++
                        });
                    }

                    newList.Tiers.Add(tier);
                }

                await context.AnimeLists.AddAsync(newList);
                await context.SaveChangesAsync();

                response.Response = new { ListId = newList.Id, Title = newList.Title };
                response.SetUserID(userId);
                return response.GenerateSuccess("Yıllara göre liste başarıyla oluşturuldu.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(4002, $"Beklenmeyen hata: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> GenerateByGenre(GenerateByGenreRequest request, ClaimsPrincipal session, ApplicationContext context, IHttpClientFactory factory, IConfiguration config)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);
                var user = await context.AppUsers.FindAsync(userId);

                if (user == null)
                    return response.GenerateError(4003, "Kullanıcı bulunamadı.");

                // MAL username kontrolü
                if (string.IsNullOrEmpty(user.MalUsername))
                    return response.GenerateError(4003, "MAL kullanıcı adı bulunamadı. Lütfen önce MAL hesabınızı bağlayın.");

                // 1. Detaylı MAL listesini çek (load.json - tüm bilgiler dahil)
                var advancedListResponse = await MalIntegrationOperations.GetAdvancedAnimeListByUsername(user.MalUsername, factory, status: 2);
                if (advancedListResponse.Errored || advancedListResponse.Response == null)
                    return response.GenerateError(4003, "MAL listesi alınamadı.");

                var advancedList = advancedListResponse.Response as MalAdvancedAnimeListResponse;
                if (advancedList == null || advancedList.Data == null || !advancedList.Data.Any())
                    return response.GenerateError(4003, "MAL listesinde anime bulunamadı.");

                // 2. Genre'e göre filtrele (genres array'inde arama yap)
                var filteredAnimes = advancedList.Data
                    .Where(a => a.Genres != null && a.Genres.Any(g => 
                        g.Name.Equals(request.GenreTag, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                if (!filteredAnimes.Any())
                    return response.GenerateError(4003, $"'{request.GenreTag}' kategorisinde anime bulunamadı.");

                // 3. Yeni Tiered liste oluştur (puanlara göre tier'lar)
                var newList = new AnimeList
                {
                    Title = $"{request.GenreTag} Listesi",
                    Mode = ListMode.Tiered,
                    AppUserId = userId,
                    CreatedAt = DateTime.Now,
                    ModTime = DateTime.Now
                };

                // 4. Puanlara göre grupla ve tier'lar oluştur (sadece puan verilmiş animeler)
                var scoreGroups = filteredAnimes
                    .Where(a => a.Score > 0)
                    .GroupBy(a => a.Score)
                    .OrderByDescending(g => g.Key)
                    .ToList();

                int tierOrder = 0;
                foreach (var scoreGroup in scoreGroups)
                {
                    var tier = new Tier
                    {
                        Title = $"{scoreGroup.Key} Puan",
                        Color = GetColorForScore(scoreGroup.Key),
                        Order = tierOrder++,
                        Items = new List<RankedItem>()
                    };

                    // Aynı puandaki animeleri alfabetik sırala
                    var sortedAnimes = scoreGroup.OrderBy(a => a.GetAnimeTitle()).ToList();

                    int rank = 1;
                    foreach (var anime in sortedAnimes)
                    {
                        tier.Items.Add(new RankedItem
                        {
                            AnimeMalId = anime.AnimeId,
                            RankInTier = rank++
                        });
                    }

                    newList.Tiers.Add(tier);
                }

                await context.AnimeLists.AddAsync(newList);
                await context.SaveChangesAsync();

                response.Response = new { ListId = newList.Id, Title = newList.Title };
                response.SetUserID(userId);
                return response.GenerateSuccess($"{request.GenreTag} kategorisine göre liste başarıyla oluşturuldu.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(4003, $"Beklenmeyen hata: {ex.Message}");
            }
        }

        /// <summary>
        /// Tarih string'inden yıl bilgisini parse eder
        /// Formatlar: 
        /// - "2011-04-15" (YYYY-MM-DD)
        /// - "10-03-21" (MM-DD-YY) - load.json standart formatı
        /// - "99-10-03" (YY-MM-DD) - alternatif format (nadir)
        /// </summary>
        private static int? ParseYearFromDateString(string dateString)
        {
            if (string.IsNullOrEmpty(dateString))
                return null;

            var dateParts = dateString.Split('-');
            if (dateParts.Length < 3)
                return null;

            int? parsedYear = null;

            // İlk kısım 4 haneli ise YYYY-MM-DD formatı
            if (dateParts[0].Length == 4 && int.TryParse(dateParts[0], out int fullYear))
            {
                parsedYear = fullYear;
            }
            // İlk kısım 2 haneli ve 13-99 arası ise, YY-MM-DD formatı olabilir
            else if (dateParts[0].Length == 2 && int.TryParse(dateParts[0], out int firstPart))
            {
                if (firstPart >= 13 && firstPart <= 99)
                {
                    // YY-MM-DD formatı: İlk kısım yıl
                    // 50-99 -> 1950-1999, 13-49 -> 1913-1949 (eski animeler için)
                    parsedYear = 1900 + firstPart;
                }
            }

            // Eğer ilk kısımdan yıl bulunamadıysa, son kısım yıl olabilir (MM-DD-YY formatı)
            if (!parsedYear.HasValue)
            {
                var yearStr = dateParts[dateParts.Length - 1];
                if (int.TryParse(yearStr, out int lastPart))
                {
                    // 4 haneli ise direkt kullan
                    if (lastPart >= 1000)
                    {
                        parsedYear = lastPart;
                    }
                    // 2 haneli yıl: YY >= 50 -> 1900+, YY < 50 -> 2000+
                    else
                    {
                        if (lastPart >= 50)
                            parsedYear = 1900 + lastPart; // 50-99 -> 1950-1999
                        else
                            parsedYear = 2000 + lastPart; // 0-49 -> 2000-2049
                    }
                }
            }

            // ÖNEMLİ: 2000'den büyük mantıksız yılları düzelt (2099, 2100+ gibi)
            // Anime yılları genelde 1900-2025 arası olur, 2000'den büyük olanlar muhtemelen yanlış parse edilmiştir
            if (parsedYear.HasValue && parsedYear.Value > 2025)
            {
                // 2099 gibi bir değer geliyorsa, muhtemelen 1999 olmalı
                // 2000'den büyük olanları 1900'lü yıllara çevir
                var year = parsedYear.Value;
                if (year >= 2090 && year <= 2099)
                {
                    // 2090-2099 -> 1990-1999
                    parsedYear = 1900 + (year - 2000);
                }
                else if (year > 2099)
                {
                    // 2100+ -> muhtemelen 1900+ olmalı (son 2 haneyi al)
                    var lastTwoDigits = year % 100;
                    if (lastTwoDigits >= 50)
                        parsedYear = 1900 + lastTwoDigits; // 50-99 -> 1950-1999
                    else
                        parsedYear = 2000 + lastTwoDigits; // 0-49 -> 2000-2049
                }
            }

            return parsedYear;
        }

        private static string GetColorForYear(int year)
        {
            // Yıla göre renk döndür (basit bir algoritma)
            var colors = new[] { "#FF7F7F", "#FFBF7F", "#FFFF7F", "#BFFF7F", "#7FFFFF", "#BF7FFF" };
            return colors[Math.Abs(year) % colors.Length];
        }

        private static string GetColorForScore(int score)
        {
            // Puana göre renk döndür
            return score switch
            {
                10 => "#FF7F7F", // S - Kırmızı
                9 => "#FFBF7F",  // A - Turuncu
                8 => "#FFFF7F",  // B - Sarı
                7 => "#BFFF7F",  // C - Açık Yeşil
                6 => "#7FFFFF",  // D - Açık Mavi
                _ => "#BF7FFF"   // F - Mor
            };
        }

        /// <summary>
        /// Jikan API'den tüm genre'ları getir
        /// </summary>
        public static async Task<BaseResponse> GetGenres(IHttpClientFactory factory)
        {
            BaseResponse response = new();

            try
            {
                var genres = await JikanService.GetGenres(factory);
                response.Response = genres;
                return response.GenerateSuccess("Kategoriler başarıyla getirildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(4004, $"Kategori getirme hatası: {ex.Message}");
            }
        }
    }
}
