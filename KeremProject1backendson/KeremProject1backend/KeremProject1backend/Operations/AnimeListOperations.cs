using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;
using System.Linq;

namespace KeremProject1backend.Operations
{
    public static class AnimeListOperations
    {
        public static async Task<BaseResponse> CreateList(CreateListRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var newList = new AnimeList
                {
                    Title = request.Title,
                    Mode = request.Mode,
                    AppUserId = userId,
                    CreatedAt = DateTime.Now,
                    ModTime = DateTime.Now
                };

                // Kullanıcı tier'ları belirlemişse onları kullan, yoksa varsayılan değerleri oluştur
                if (request.Tiers != null && request.Tiers.Any())
                {
                    // Kullanıcının belirlediği tier'ları ekle
                    foreach (var tierDto in request.Tiers.OrderBy(t => t.Order))
                    {
                        newList.Tiers.Add(new Tier
                        {
                            Title = tierDto.Title,
                            Color = tierDto.Color,
                            Order = tierDto.Order
                        });
                    }
                }
                else
                {
                    // Varsayılan tier'ları oluştur (kullanıcı belirtmemişse)
                    if (request.Mode == ListMode.Tiered || request.Mode == ListMode.Fusion)
                    {
                        // Tiered veya Fusion modunda varsayılan S-F tier'ları
                        newList.Tiers.Add(new Tier { Title = "S", Color = "#FF7F7F", Order = 0 });
                        newList.Tiers.Add(new Tier { Title = "A", Color = "#FFBF7F", Order = 1 });
                        newList.Tiers.Add(new Tier { Title = "B", Color = "#FFFF7F", Order = 2 });
                        newList.Tiers.Add(new Tier { Title = "C", Color = "#BFFF7F", Order = 3 });
                        newList.Tiers.Add(new Tier { Title = "D", Color = "#7FFFFF", Order = 4 });
                        newList.Tiers.Add(new Tier { Title = "F", Color = "#BF7FFF", Order = 5 });
                    }
                    else if (request.Mode == ListMode.Ranked)
                    {
                        // Ranked modunda tek bir tier
                        newList.Tiers.Add(new Tier { Title = "Ranked", Color = "#FFFFFF", Order = 0 });
                    }
                }

                // Ranked modunda sadece 1 tier olmalı kontrolü
                if (request.Mode == ListMode.Ranked && newList.Tiers.Count > 1)
                {
                    return response.GenerateError(3001, "Ranked modunda sadece bir tier olabilir.");
                }

                // En az bir tier olmalı
                if (!newList.Tiers.Any())
                {
                    return response.GenerateError(3002, "En az bir tier belirtilmelidir.");
                }

                await context.AnimeLists.AddAsync(newList);
                await context.SaveChangesAsync();

                response.Response = new { ListId = newList.Id };
                response.SetUserID(userId);
                return response.GenerateSuccess("Liste başarıyla oluşturuldu.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3003, $"Liste oluşturma hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> SaveList(SaveListRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == request.ListId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3004, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                // Veritabanındaki mevcut Tier'ları ve Item'ları SİL
                foreach (var tier in list.Tiers)
                {
                    context.RankedItems.RemoveRange(tier.Items);
                }
                context.Tiers.RemoveRange(list.Tiers);

                // Frontend'den gelen yeni veriyi ekle
                foreach (var tierDto in request.Tiers.OrderBy(t => t.Order))
                {
                    var newTier = new Tier
                    {
                        Title = tierDto.Title,
                        Color = tierDto.Color,
                        Order = tierDto.Order,
                        AnimeListId = list.Id
                    };

                    foreach (var itemDto in tierDto.Items.OrderBy(i => i.RankInTier))
                    {
                        var newItem = new RankedItem
                        {
                            AnimeMalId = itemDto.AnimeMalId,
                            RankInTier = itemDto.RankInTier
                        };
                        newTier.Items.Add(newItem);
                    }

                    list.Tiers.Add(newTier);
                }

                list.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Liste başarıyla kaydedildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3003, $"Liste kaydetme hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> GetList(int listId, ClaimsPrincipal? session, ApplicationContext context, IHttpClientFactory httpClientFactory, IConfiguration? config = null)
        {
            BaseResponse response = new();

            try
            {
                // Kullanıcı giriş yapmışsa userId'yi al
                int? userId = null;
                if (session != null)
                {
                    try
                    {
                        userId = SessionService.GetUserId(session);
                    }
                    catch { }
                }

                // Önce kendi listesini kontrol et, yoksa public liste olup olmadığını kontrol et
                var list = await context.AnimeLists
                    .AsNoTracking()
                    .Include(l => l.Tiers.OrderBy(t => t.Order))
                    .ThenInclude(t => t.Items.OrderBy(i => i.RankInTier))
                    .FirstOrDefaultAsync(l => l.Id == listId && (userId.HasValue && l.AppUserId == userId.Value || l.IsPublic));

                if (list == null)
                    return response.GenerateError(3004, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                // Eğer liste başkasına aitse ve public değilse erişim yok
                if (userId.HasValue && list.AppUserId != userId.Value && !list.IsPublic)
                    return response.GenerateError(3004, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");
                else if (!userId.HasValue && !list.IsPublic)
                    return response.GenerateError(3004, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                var listDto = new AnimeListDto
                {
                    Id = list.Id,
                    Title = list.Title,
                    Mode = list.Mode.ToString(),
                    Tiers = new List<TierDto>()
                };

                // Tüm anime ID'lerini topla (optimizasyon için toplu çekme)
                var allAnimeIds = list.Tiers
                    .SelectMany(t => t.Items)
                    .Select(i => i.AnimeMalId)
                    .Distinct()
                    .ToList();

                // HIZLI YÖNTEM: Eğer kullanıcının MAL username'i varsa, load.json'dan tüm animeleri çek
                // Bu çok daha hızlı çünkü tek istekle 300 anime geliyor (MyAnimeListApi.md'deki yöntem)
                // Sadece liste sahibinin MAL username'ini kullan
                var ownerUser = await context.AppUsers.FindAsync(list.AppUserId);
                if (ownerUser != null && !string.IsNullOrEmpty(ownerUser.MalUsername))
                {
                    try
                    {
                        // load.json'dan kullanıcının tüm listesini çek (çok hızlı!)
                        var loadJsonList = await MalOauthService.GetUserAnimeListFromLoadJson(
                            ownerUser.MalUsername, 
                            httpClientFactory, 
                            status: 2);

                        if (loadJsonList != null && loadJsonList.Data != null && loadJsonList.Data.Any())
                        {
                            // load.json'dan gelen tüm animeleri cache'e kaydet (çok hızlı!)
                            var now = DateTime.UtcNow;
                            var loadJsonAnimes = loadJsonList.Data
                                .Where(d => d.Node != null)
                                .Select(d => new
                                {
                                    MalId = d.Node.Id,
                                    Title = d.Node.Title ?? $"Anime {d.Node.Id}",
                                    ImageUrl = d.Node.MainPicture?.Medium ?? d.Node.MainPicture?.Large ?? string.Empty
                                })
                                .ToList();

                            // Bulk cache update (sadece yeni olanları ekle, mevcutları güncelle)
                            var existingCaches = await context.AnimeCaches
                                .Where(a => loadJsonAnimes.Select(x => x.MalId).Contains(a.MalId))
                                .ToDictionaryAsync(a => a.MalId);

                            var toAdd = new List<AnimeCache>();
                            foreach (var anime in loadJsonAnimes)
                            {
                                if (existingCaches.TryGetValue(anime.MalId, out var existing))
                                {
                                    existing.Title = anime.Title;
                                    existing.ImageUrl = anime.ImageUrl;
                                    existing.LastUpdated = now;
                                }
                                else
                                {
                                    toAdd.Add(new AnimeCache
                                    {
                                        MalId = anime.MalId,
                                        Title = anime.Title,
                                        ImageUrl = anime.ImageUrl,
                                        LastUpdated = now,
                                        ExpiresAt = now.AddDays(30)
                                    });
                                }
                            }

                            if (toAdd.Any())
                                context.AnimeCaches.AddRange(toAdd);

                            try
                            {
                                await context.SaveChangesAsync();
                            }
                            catch
                            {
                                // Cache save hatası ignore et
                            }
                        }
                    }
                    catch
                    {
                        // load.json başarısız olursa devam et, normal yöntemle çek
                    }
                }

                // Anime detaylarını toplu olarak cache'den veya API'den çek
                var animeDetails = await AnimeCacheService.GetAnimeDetailsBatch(
                    allAnimeIds,
                    context,
                    httpClientFactory,
                    config);

                // Her tier için anime detaylarını cache'den al
                foreach (var tier in list.Tiers.OrderBy(t => t.Order))
                {
                    var tierDto = new TierDto
                    {
                        Id = tier.Id,
                        Title = tier.Title,
                        Color = tier.Color,
                        Order = tier.Order,
                        Items = new List<RankedItemDto>()
                    };

                    foreach (var item in tier.Items.OrderBy(i => i.RankInTier))
                    {
                        var details = animeDetails.GetValueOrDefault(item.AnimeMalId, 
                            (Title: $"Anime {item.AnimeMalId}", ImageUrl: string.Empty));
                        
                        tierDto.Items.Add(new RankedItemDto
                        {
                            Id = item.Id,
                            AnimeMalId = item.AnimeMalId,
                            RankInTier = item.RankInTier,
                            Title = details.Title,
                            ImageUrl = details.ImageUrl
                        });
                    }

                    listDto.Tiers.Add(tierDto);
                }

                // Görsel linkini oluştur (session varsa)
                string? listImageLink = null;
                if (session != null && config != null && !string.IsNullOrEmpty(list.ListImageLink))
                {
                    string downloadServiceLink = config["AppSettings:FileSettings:DownloadServiceLink"] ?? "https://localhost:7132/api/file/download";
                    string secretKey = config["AppSettings:FileSettings:FileSecretKey"] ?? "ANIME_RANKER_FILE_SECRET_KEY_2024";
                    listImageLink = FileService.GenerateFileLinkWithSecret(list.ListImageLink, FileType.List, session, downloadServiceLink, secretKey);
                }

                // Liste sahibi bilgisi ekle (public liste ise)
                var listResponse = new
                {
                    List = listDto,
                    OwnerId = list.AppUserId,
                    OwnerUsername = (await context.AppUsers.FindAsync(list.AppUserId))?.UserName ?? "Unknown",
                    IsPublic = list.IsPublic,
                    IsOwner = userId.HasValue && list.AppUserId == userId.Value,
                    ListImageLink = listImageLink // Liste görseli (tam URL)
                };

                response.Response = listResponse;
                if (userId.HasValue)
                    response.SetUserID(userId.Value);
                return response.GenerateSuccess("Liste başarıyla çekildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3005, $"Liste getirme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Bir kullanıcının tüm public listelerini getirir (profil sayfası için)
        /// </summary>
        public static async Task<BaseResponse> GetUserPublicLists(int targetUserId, ClaimsPrincipal? session, ApplicationContext context, IConfiguration? configuration = null)
        {
            BaseResponse response = new();

            try
            {
                // Kullanıcı var mı kontrol et
                var user = await context.AppUsers.FindAsync(targetUserId);
                if (user == null)
                    return response.GenerateError(3051, "Kullanıcı bulunamadı.");

                // Giriş yapmış kullanıcının ID'si (varsa)
                int? currentUserId = null;
                if (session != null)
                {
                    try
                    {
                        currentUserId = SessionService.GetUserId(session);
                    }
                    catch { }
                }

                // Kullanıcının tüm public listelerini getir
                var listsData = await context.AnimeLists
                    .AsNoTracking()
                    .Include(l => l.AppUser)
                    .Where(l => l.AppUserId == targetUserId && l.IsPublic)
                    .OrderByDescending(l => l.CreatedAt)
                    .Select(l => new
                    {
                        l.Id,
                        l.Title,
                        Mode = l.Mode.ToString(),
                        l.CreatedAt,
                        l.ModTime,
                        TierCount = l.Tiers.Count,
                        l.ViewCount,
                        l.LikeCount,
                        AuthorUsername = l.AppUser.UserName,
                        AuthorId = l.AppUserId,
                        l.ListImageLink
                    })
                    .ToListAsync();

                // Tüm liste ID'lerini al
                var listIds = listsData.Select(l => l.Id).ToList();

                // Tüm item count'ları tek sorguda al
                var itemCounts = await context.RankedItems
                    .AsNoTracking()
                    .Where(i => listIds.Contains(i.Tier.AnimeListId))
                    .GroupBy(i => i.Tier.AnimeListId)
                    .Select(g => new { ListId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.ListId, x => x.Count);

                // Beğeni durumunu kontrol et (eğer giriş yapmışsa)
                var likedListIds = new HashSet<int>();
                if (currentUserId.HasValue)
                {
                    likedListIds = (await context.ListLikes
                        .AsNoTracking()
                        .Where(l => l.AppUserId == currentUserId.Value && listIds.Contains(l.AnimeListId))
                        .Select(l => l.AnimeListId)
                        .ToListAsync())
                        .ToHashSet();
                }

                // Görsel linklerini oluştur
                string downloadServiceLink = configuration?["AppSettings:FileSettings:DownloadServiceLink"] ?? "https://localhost:7132/api/file/download";
                string secretKey = configuration?["AppSettings:FileSettings:FileSecretKey"] ?? "ANIME_RANKER_FILE_SECRET_KEY_2024";

                // Sonuçları birleştir
                var lists = listsData.Select(l => new
                {
                    l.Id,
                    l.Title,
                    l.Mode,
                    l.CreatedAt,
                    l.ModTime,
                    l.TierCount,
                    ItemCount = itemCounts.GetValueOrDefault(l.Id, 0),
                    l.ViewCount,
                    l.LikeCount,
                    l.AuthorUsername,
                    l.AuthorId,
                    IsLiked = likedListIds.Contains(l.Id),
                    ListImageLink = !string.IsNullOrEmpty(l.ListImageLink) && session != null
                        ? FileService.GenerateFileLinkWithSecret(l.ListImageLink, FileType.List, session, downloadServiceLink, secretKey)
                        : null // Liste görseli (tam URL) - session yoksa null
                }).ToList();

                response.Response = new
                {
                    Lists = lists,
                    UserId = targetUserId,
                    Username = user.UserName,
                    TotalCount = lists.Count
                };

                if (currentUserId.HasValue)
                    response.SetUserID(currentUserId.Value);

                return response.GenerateSuccess("Kullanıcının public listeleri başarıyla getirildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3052, $"Liste getirme hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> GetAllLists(ClaimsPrincipal session, ApplicationContext context, IConfiguration? configuration = null)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                // Önce listeleri çek
                var listsData = await context.AnimeLists
                    .AsNoTracking()
                    .Where(l => l.AppUserId == userId)
                    .OrderByDescending(l => l.CreatedAt)
                    .Select(l => new
                    {
                        l.Id,
                        l.Title,
                        Mode = l.Mode.ToString(),
                        l.CreatedAt,
                        l.ModTime,
                        TierCount = l.Tiers.Count,
                        l.ListImageLink
                    })
                    .ToListAsync();

                // Tüm liste ID'lerini al
                var listIds = listsData.Select(l => l.Id).ToList();

                // Tüm item count'ları tek sorguda al
                var itemCounts = await context.RankedItems
                    .AsNoTracking()
                    .Where(i => listIds.Contains(i.Tier.AnimeListId))
                    .GroupBy(i => i.Tier.AnimeListId)
                    .Select(g => new { ListId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.ListId, x => x.Count);

                // Görsel linklerini oluştur
                string downloadServiceLink = configuration?["AppSettings:FileSettings:DownloadServiceLink"] ?? "https://localhost:7132/api/file/download";
                string secretKey = configuration?["AppSettings:FileSettings:FileSecretKey"] ?? "ANIME_RANKER_FILE_SECRET_KEY_2024";

                // Sonuçları birleştir (userId bilgisi eklendi)
                var lists = listsData.Select(l => new
                {
                    l.Id,
                    l.Title,
                    l.Mode,
                    l.CreatedAt,
                    l.ModTime,
                    l.TierCount,
                    ItemCount = itemCounts.GetValueOrDefault(l.Id, 0),
                    UserId = userId, // Liste sahibinin userId'si
                    ListImageLink = !string.IsNullOrEmpty(l.ListImageLink)
                        ? FileService.GenerateFileLinkWithSecret(l.ListImageLink, FileType.List, session, downloadServiceLink, secretKey)
                        : null // Liste görseli (tam URL)
                }).ToList();

                response.Response = lists;
                response.SetUserID(userId);
                return response.GenerateSuccess("Listeler başarıyla çekildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3006, $"Liste getirme hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> ConvertToFusion(int listId, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == listId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3007, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                if (list.Mode != ListMode.Tiered)
                    return response.GenerateError(3008, "Sadece Tiered modundaki listeler Fusion moduna dönüştürülebilir.");

                // Her tier'daki item'ları RankInTier'e göre sırala ve otomatik olarak 1, 2, 3... şeklinde numaralandır
                foreach (var tier in list.Tiers.OrderBy(t => t.Order))
                {
                    int rank = 1;
                    foreach (var item in tier.Items.OrderBy(i => i.RankInTier))
                    {
                        item.RankInTier = rank++;
                    }
                }

                // Modu Fusion'a çevir
                list.Mode = ListMode.Fusion;
                list.ModTime = DateTime.Now;

                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Liste başarıyla Fusion moduna dönüştürüldü.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3009, $"Dönüştürme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Tiered veya Fusion listelerini Ranked moduna çevir (tüm tier'ları birleştirip 1,2,3 sıralaması yap)
        /// </summary>
        public static async Task<BaseResponse> ConvertToRanked(int listId, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == listId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3010, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                if (list.Mode != ListMode.Tiered && list.Mode != ListMode.Fusion)
                    return response.GenerateError(3011, "Sadece Tiered veya Fusion modundaki listeler Ranked moduna dönüştürülebilir.");

                // Tüm tier'lardaki item'ları topla
                var allItems = new List<RankedItem>();
                foreach (var tier in list.Tiers.OrderBy(t => t.Order))
                {
                    foreach (var item in tier.Items.OrderBy(i => i.RankInTier))
                    {
                        allItems.Add(item);
                    }
                }

                // Tüm tier'ları sil
                foreach (var tier in list.Tiers)
                {
                    context.RankedItems.RemoveRange(tier.Items);
                }
                context.Tiers.RemoveRange(list.Tiers);

                // Yeni tek bir "Ranked" tier'ı oluştur
                var rankedTier = new Tier
                {
                    Title = "Ranked",
                    Color = "#FFFFFF",
                    Order = 0,
                    Items = new List<RankedItem>()
                };

                // Tüm item'ları yeni tier'a ekle ve 1,2,3... şeklinde sırala
                int rank = 1;
                foreach (var item in allItems)
                {
                    rankedTier.Items.Add(new RankedItem
                    {
                        AnimeMalId = item.AnimeMalId,
                        RankInTier = rank++
                    });
                }

                list.Tiers.Add(rankedTier);
                list.Mode = ListMode.Ranked;
                list.ModTime = DateTime.Now;

                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Liste başarıyla Ranked moduna dönüştürüldü.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3012, $"Dönüştürme hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> DeleteList(int listId, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == listId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3010, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                // Cascade delete ile tüm tier'lar ve item'lar otomatik silinecek
                context.AnimeLists.Remove(list);
                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Liste başarıyla silindi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3011, $"Liste silme hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> UpdateListTitle(int listId, string newTitle, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .FirstOrDefaultAsync(l => l.Id == listId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3012, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                list.Title = newTitle;
                list.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Liste başlığı başarıyla güncellendi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3013, $"Başlık güncelleme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Listeye item ekle
        /// </summary>
        public static async Task<BaseResponse> AddItem(AddItemRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .FirstOrDefaultAsync(l => l.Id == request.ListId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3015, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                var tier = list.Tiers.FirstOrDefault(t => t.Id == request.TierId);
                if (tier == null)
                    return response.GenerateError(3016, "Tier bulunamadı.");

                // Duplicate kontrolü
                if (tier.Items.Any(i => i.AnimeMalId == request.AnimeMalId))
                    return response.GenerateError(3017, "Bu anime zaten bu tier'da mevcut.");

                // Rank belirleme
                int newRank = request.RankInTier ?? (tier.Items.Any() ? tier.Items.Max(i => i.RankInTier) + 1 : 1);

                // Eğer rank belirtilmişse, diğer item'ları kaydır
                if (request.RankInTier.HasValue)
                {
                    var itemsToShift = tier.Items.Where(i => i.RankInTier >= request.RankInTier.Value).ToList();
                    foreach (var item in itemsToShift)
                    {
                        item.RankInTier++;
                    }
                }

                var newItem = new RankedItem
                {
                    AnimeMalId = request.AnimeMalId,
                    TierId = request.TierId,
                    RankInTier = newRank
                };

                await context.RankedItems.AddAsync(newItem);
                list.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.Response = new { ItemId = newItem.Id, RankInTier = newItem.RankInTier };
                response.SetUserID(userId);
                return response.GenerateSuccess("Item başarıyla eklendi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3018, $"Item ekleme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Listeden item sil
        /// </summary>
        public static async Task<BaseResponse> RemoveItem(RemoveItemRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var item = await context.RankedItems
                    .Include(i => i.Tier)
                    .ThenInclude(t => t.AnimeList)
                    .FirstOrDefaultAsync(i => i.Id == request.ItemId);

                if (item == null)
                    return response.GenerateError(3019, "Item bulunamadı.");

                if (item.Tier.AnimeList.AppUserId != userId)
                    return response.GenerateError(3020, "Bu item üzerinde yetkiniz yok.");

                var tierId = item.TierId;
                var rank = item.RankInTier;

                // Item'ı sil
                context.RankedItems.Remove(item);

                // Diğer item'ların rank'larını güncelle
                var itemsToShift = await context.RankedItems
                    .Where(i => i.TierId == tierId && i.RankInTier > rank)
                    .ToListAsync();

                foreach (var itemToShift in itemsToShift)
                {
                    itemToShift.RankInTier--;
                }

                item.Tier.AnimeList.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Item başarıyla silindi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3021, $"Item silme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Listeye tier ekle
        /// </summary>
        public static async Task<BaseResponse> AddTier(AddTierRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .FirstOrDefaultAsync(l => l.Id == request.ListId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3022, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                // Ranked modda sadece 1 tier olabilir
                if (list.Mode == ListMode.Ranked && list.Tiers.Any())
                    return response.GenerateError(3023, "Ranked modda sadece bir tier olabilir.");

                // Order belirleme
                int newOrder = request.Order ?? (list.Tiers.Any() ? list.Tiers.Max(t => t.Order) + 1 : 0);

                // Eğer order belirtilmişse, diğer tier'ları kaydır
                if (request.Order.HasValue)
                {
                    var tiersToShift = list.Tiers.Where(t => t.Order >= request.Order.Value).ToList();
                    foreach (var tier in tiersToShift)
                    {
                        tier.Order++;
                    }
                }

                var newTier = new Tier
                {
                    Title = request.Title,
                    Color = request.Color,
                    Order = newOrder,
                    AnimeListId = list.Id
                };

                await context.Tiers.AddAsync(newTier);
                list.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.Response = new { TierId = newTier.Id, Order = newTier.Order };
                response.SetUserID(userId);
                return response.GenerateSuccess("Tier başarıyla eklendi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3024, $"Tier ekleme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Tier güncelle
        /// </summary>
        public static async Task<BaseResponse> UpdateTier(UpdateTierRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var tier = await context.Tiers
                    .Include(t => t.AnimeList)
                    .FirstOrDefaultAsync(t => t.Id == request.TierId);

                if (tier == null)
                    return response.GenerateError(3025, "Tier bulunamadı.");

                if (tier.AnimeList.AppUserId != userId)
                    return response.GenerateError(3026, "Bu tier üzerinde yetkiniz yok.");

                // Ranked modda tier sayısı kontrolü
                if (request.Order.HasValue && tier.AnimeList.Mode == ListMode.Ranked)
                {
                    var list = await context.AnimeLists
                        .Include(l => l.Tiers)
                        .FirstOrDefaultAsync(l => l.Id == tier.AnimeListId);
                    
                    if (list != null && list.Tiers.Count > 1)
                        return response.GenerateError(3027, "Ranked modda sadece bir tier olabilir.");
                }

                if (!string.IsNullOrWhiteSpace(request.Title))
                    tier.Title = request.Title;

                if (!string.IsNullOrWhiteSpace(request.Color))
                    tier.Color = request.Color;

                if (request.Order.HasValue)
                {
                    var list = await context.AnimeLists
                        .Include(l => l.Tiers)
                        .FirstOrDefaultAsync(l => l.Id == tier.AnimeListId);

                    if (list != null)
                    {
                        var oldOrder = tier.Order;
                        var newOrder = request.Order.Value;

                        if (oldOrder != newOrder)
                        {
                            // Order değişikliği için diğer tier'ları kaydır
                            if (newOrder > oldOrder)
                            {
                                var tiersToShift = list.Tiers
                                    .Where(t => t.Id != tier.Id && t.Order > oldOrder && t.Order <= newOrder)
                                    .ToList();
                                foreach (var t in tiersToShift)
                                {
                                    t.Order--;
                                }
                            }
                            else
                            {
                                var tiersToShift = list.Tiers
                                    .Where(t => t.Id != tier.Id && t.Order >= newOrder && t.Order < oldOrder)
                                    .ToList();
                                foreach (var t in tiersToShift)
                                {
                                    t.Order++;
                                }
                            }
                            tier.Order = newOrder;
                        }
                    }
                }

                tier.AnimeList.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Tier başarıyla güncellendi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3028, $"Tier güncelleme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Tier sil
        /// </summary>
        public static async Task<BaseResponse> RemoveTier(RemoveTierRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var tier = await context.Tiers
                    .Include(t => t.AnimeList)
                    .Include(t => t.Items)
                    .FirstOrDefaultAsync(t => t.Id == request.TierId);

                if (tier == null)
                    return response.GenerateError(3029, "Tier bulunamadı.");

                if (tier.AnimeList.AppUserId != userId)
                    return response.GenerateError(3030, "Bu tier üzerinde yetkiniz yok.");

                // Ranked modda tier silinemez
                if (tier.AnimeList.Mode == ListMode.Ranked)
                    return response.GenerateError(3031, "Ranked modda tier silinemez.");

                // Item'ları başka tier'a taşı veya sil
                if (request.MoveItemsToTierId.HasValue)
                {
                    var targetTier = await context.Tiers
                        .Include(t => t.Items)
                        .FirstOrDefaultAsync(t => t.Id == request.MoveItemsToTierId.Value && t.AnimeListId == tier.AnimeListId);

                    if (targetTier == null)
                        return response.GenerateError(3032, "Hedef tier bulunamadı.");

                    int maxRank = targetTier.Items.Any() ? targetTier.Items.Max(i => i.RankInTier) : 0;
                    foreach (var item in tier.Items)
                    {
                        item.TierId = targetTier.Id;
                        item.RankInTier = ++maxRank;
                    }
                }
                else
                {
                    // Item'ları sil
                    context.RankedItems.RemoveRange(tier.Items);
                }

                // Tier'ı sil
                context.Tiers.Remove(tier);

                // Diğer tier'ların order'larını güncelle
                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .FirstOrDefaultAsync(l => l.Id == tier.AnimeListId);

                if (list != null)
                {
                    var tiersToShift = list.Tiers
                        .Where(t => t.Order > tier.Order)
                        .ToList();
                    foreach (var t in tiersToShift)
                    {
                        t.Order--;
                    }
                    list.ModTime = DateTime.Now;
                }

                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Tier başarıyla silindi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3033, $"Tier silme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Duplicate item kontrolü
        /// </summary>
        public static async Task<BaseResponse> CheckDuplicate(CheckDuplicateRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == request.ListId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3034, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                var existingItem = list.Tiers
                    .SelectMany(t => t.Items)
                    .FirstOrDefault(i => i.AnimeMalId == request.AnimeMalId);

                var duplicateCheck = new DuplicateCheckDto
                {
                    IsDuplicate = existingItem != null
                };

                if (existingItem != null)
                {
                    var tier = list.Tiers.FirstOrDefault(t => t.Items.Any(i => i.Id == existingItem.Id));
                    duplicateCheck.ExistingItemId = existingItem.Id;
                    duplicateCheck.ExistingTierId = tier?.Id;
                    duplicateCheck.ExistingTierTitle = tier?.Title;
                }

                response.Response = duplicateCheck;
                response.SetUserID(userId);
                return response.GenerateSuccess(duplicateCheck.IsDuplicate ? "Bu anime listede mevcut." : "Bu anime listede yok.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3035, $"Duplicate kontrol hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Liste istatistikleri
        /// </summary>
        public static async Task<BaseResponse> GetListStatistics(int listId, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .AsNoTracking()
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == listId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3036, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                var statistics = new ListStatisticsDto
                {
                    TotalItems = list.Tiers.Sum(t => t.Items.Count),
                    TotalTiers = list.Tiers.Count,
                    UniqueAnimeCount = list.Tiers.SelectMany(t => t.Items).Select(i => i.AnimeMalId).Distinct().Count(),
                    CreatedAt = list.CreatedAt,
                    LastModified = list.ModTime
                };

                foreach (var tier in list.Tiers.OrderBy(t => t.Order))
                {
                    statistics.ItemsPerTier[tier.Title] = tier.Items.Count;
                }

                response.Response = statistics;
                response.SetUserID(userId);
                return response.GenerateSuccess("Liste istatistikleri başarıyla getirildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3037, $"İstatistik getirme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// İki item'ın rank'ını değiştir
        /// </summary>
        public static async Task<BaseResponse> SwapRanks(SwapRanksRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .FirstOrDefaultAsync(l => l.Id == request.ListId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3038, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                var item1 = await context.RankedItems
                    .Include(i => i.Tier)
                    .FirstOrDefaultAsync(i => i.Id == request.ItemId1);

                var item2 = await context.RankedItems
                    .Include(i => i.Tier)
                    .FirstOrDefaultAsync(i => i.Id == request.ItemId2);

                if (item1 == null || item2 == null)
                    return response.GenerateError(3039, "Item'lardan biri bulunamadı.");

                // Aynı tier'da mı kontrol et
                if (item1.TierId != item2.TierId)
                    return response.GenerateError(3040, "Item'lar aynı tier'da olmalı.");

                // Rank'ları değiştir
                int tempRank = item1.RankInTier;
                item1.RankInTier = item2.RankInTier;
                item2.RankInTier = tempRank;

                list.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Rank'lar başarıyla değiştirildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3041, $"Rank değiştirme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Tier içindeki rank'ları otomatik düzenle (1, 2, 3...)
        /// </summary>
        public static async Task<BaseResponse> ResetRanks(ResetRanksRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var tier = await context.Tiers
                    .Include(t => t.AnimeList)
                    .Include(t => t.Items)
                    .FirstOrDefaultAsync(t => t.Id == request.TierId);

                if (tier == null)
                    return response.GenerateError(3042, "Tier bulunamadı.");

                if (tier.AnimeList.AppUserId != userId)
                    return response.GenerateError(3043, "Bu tier üzerinde yetkiniz yok.");

                // Item'ları mevcut rank'a göre sırala ve yeniden numaralandır
                var sortedItems = tier.Items.OrderBy(i => i.RankInTier).ToList();
                int rank = 1;
                foreach (var item in sortedItems)
                {
                    item.RankInTier = rank++;
                }

                tier.AnimeList.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Rank'lar başarıyla sıfırlandı.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3044, $"Rank sıfırlama hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Toplu item ekleme
        /// </summary>
        public static async Task<BaseResponse> BulkAddItems(BulkAddItemsRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == request.ListId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3045, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                var tier = list.Tiers.FirstOrDefault(t => t.Id == request.TierId);
                if (tier == null)
                    return response.GenerateError(3046, "Tier bulunamadı.");

                int maxRank = tier.Items.Any() ? tier.Items.Max(i => i.RankInTier) : 0;
                int addedCount = 0;
                int skippedCount = 0;

                foreach (var animeMalId in request.AnimeMalIds)
                {
                    // Duplicate kontrolü
                    if (request.SkipDuplicates && tier.Items.Any(i => i.AnimeMalId == animeMalId))
                    {
                        skippedCount++;
                        continue;
                    }

                    var newItem = new RankedItem
                    {
                        AnimeMalId = animeMalId,
                        TierId = request.TierId,
                        RankInTier = ++maxRank
                    };

                    await context.RankedItems.AddAsync(newItem);
                    addedCount++;
                }

                list.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.Response = new { AddedCount = addedCount, SkippedCount = skippedCount };
                response.SetUserID(userId);
                return response.GenerateSuccess($"{addedCount} item eklendi, {skippedCount} item atlandı.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3047, $"Toplu item ekleme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Toplu item silme
        /// </summary>
        public static async Task<BaseResponse> BulkRemoveItems(BulkRemoveItemsRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == request.ListId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(3048, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                var itemsToRemove = await context.RankedItems
                    .Include(i => i.Tier)
                    .Where(i => request.ItemIds.Contains(i.Id) && i.Tier.AnimeListId == request.ListId)
                    .ToListAsync();

                if (!itemsToRemove.Any())
                    return response.GenerateError(3049, "Silinecek item bulunamadı.");

                // Tier bazında rank'ları güncelle
                var itemsByTier = itemsToRemove.GroupBy(i => i.TierId);
                foreach (var tierGroup in itemsByTier)
                {
                    var tierId = tierGroup.Key;
                    var ranksToRemove = tierGroup.Select(i => i.RankInTier).OrderBy(r => r).ToList();

                    foreach (var rankToRemove in ranksToRemove)
                    {
                        var itemsToShift = await context.RankedItems
                            .Where(i => i.TierId == tierId && i.RankInTier > rankToRemove)
                            .ToListAsync();

                        foreach (var item in itemsToShift)
                        {
                            item.RankInTier--;
                        }
                    }
                }

                context.RankedItems.RemoveRange(itemsToRemove);
                list.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.Response = new { RemovedCount = itemsToRemove.Count };
                response.SetUserID(userId);
                return response.GenerateSuccess($"{itemsToRemove.Count} item başarıyla silindi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3050, $"Toplu item silme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Liste görseli yükleme
        /// </summary>
        public static async Task<BaseResponse> UploadListImage(
            int listId,
            ClaimsPrincipal session,
            IFormFile? file,
            ApplicationContext context,
            IConfiguration configuration)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                // Dosya kontrolü
                if (file == null || file.Length == 0)
                    return response.GenerateError(3101, "Dosya seçilmedi.");

                // Dosya tipi kontrolü
                string[] allowedExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
                string fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
                if (!allowedExtensions.Contains(fileExtension))
                    return response.GenerateError(3102, "Geçersiz dosya tipi. Sadece resim dosyaları kabul edilir (JPG, JPEG, PNG, GIF, WEBP).");

                // Dosya boyutu kontrolü (max 5MB)
                const long maxFileSize = 5 * 1024 * 1024; // 5MB
                if (file.Length > maxFileSize)
                    return response.GenerateError(3103, "Dosya boyutu çok büyük. Maksimum 5MB.");

                // Listeyi bul ve yetki kontrolü
                var list = await context.AnimeLists.FindAsync(listId);
                if (list == null)
                    return response.GenerateError(3104, "Liste bulunamadı.");

                if (list.AppUserId != userId)
                    return response.GenerateError(3105, "Bu liste üzerinde yetkiniz yok.");

                // Dosya dizinlerini al
                string baseDirectory = configuration["AppSettings:FileSettings:BaseDirectory"] ?? "Files";
                string listDirectory = Path.Combine(baseDirectory, "Lists");
                
                // Dizin yoksa oluştur
                if (!Directory.Exists(listDirectory))
                    Directory.CreateDirectory(listDirectory);

                // Eski liste görselini sil (varsa)
                if (!string.IsNullOrEmpty(list.ListImageLink))
                {
                    string oldFilePath = FileService.GetFilePath(list.ListImageLink, FileType.List, baseDirectory);
                    if (File.Exists(oldFilePath))
                    {
                        try
                        {
                            File.Delete(oldFilePath);
                        }
                        catch
                        {
                            // Eski dosya silinemezse devam et
                        }
                    }
                }

                // Yeni dosya adı oluştur: listId_timestamp_originalname
                string timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
                string safeFileName = Path.GetFileNameWithoutExtension(file.FileName)
                    .Replace(" ", "_")
                    .Replace("..", "")
                    .Replace("/", "_")
                    .Replace("\\", "_");
                safeFileName = safeFileName.Length > 50 ? safeFileName.Substring(0, 50) : safeFileName;
                string newFileName = $"{listId.ToString().PadLeft(7, '0')}_{timestamp}_{safeFileName}{fileExtension}";
                string filePath = Path.Combine(listDirectory, newFileName);

                // Dosyayı kaydet
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                // Liste bilgisini güncelle
                list.ListImageLink = newFileName;
                list.ModTime = DateTime.Now;

                await context.SaveChangesAsync();

                // Güvenli download linki oluştur
                string downloadServiceLink = configuration["AppSettings:FileSettings:DownloadServiceLink"] ?? "https://localhost:7132/api/file/download";
                string secretKey = configuration["AppSettings:FileSettings:FileSecretKey"] ?? "ANIME_RANKER_FILE_SECRET_KEY_2024";
                string imageLink = FileService.GenerateFileLinkWithSecret(newFileName, FileType.List, session, downloadServiceLink, secretKey);

                response.Response = new { ImageLink = imageLink, FileName = newFileName };
                response.SetUserID(userId);
                return response.GenerateSuccess("Liste görseli başarıyla yüklendi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(3106, $"Liste görseli yüklenirken hata: {ex.Message}");
            }
        }
    }
}
