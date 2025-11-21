using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace KeremProject1backend.Operations
{
    public static class RecommendationOperations
    {
        public static async Task<BaseResponse> GetRecommendations(ClaimsPrincipal session, ApplicationContext context, IHttpClientFactory httpClientFactory, IConfiguration config, int limit = 10)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                // Kullanıcının izlediği animeleri al
                var malListResponse = await MalIntegrationOperations.GetMyAnimeList(session, context, httpClientFactory, config);
                if (malListResponse.Errored || malListResponse.Response == null)
                {
                    return response.GenerateError(13001, "MAL listesi alınamadı. Öneriler için MAL hesabınızı bağlamanız gerekiyor.");
                }

                var malList = malListResponse.Response as MalAnimeListResponse;
                if (malList?.Data == null || !malList.Data.Any())
                {
                    return response.GenerateError(13002, "İzlediğiniz anime bulunamadı.");
                }

                var userAnimeIds = malList.Data.Select(d => d.Node.Id).ToList();

                // Diğer kullanıcıların listelerinden benzer animeleri bul
                var similarUsers = await context.ListLikes
                    .AsNoTracking()
                    .Include(l => l.AnimeList)
                    .ThenInclude(al => al.Tiers)
                    .ThenInclude(t => t.Items)
                    .Where(l => l.AppUserId != userId)
                    .SelectMany(l => l.AnimeList.Tiers.SelectMany(t => t.Items))
                    .Where(i => userAnimeIds.Contains(i.AnimeMalId))
                    .GroupBy(i => i.AnimeMalId)
                    .Select(g => new { AnimeId = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .Take(20)
                    .Select(x => x.AnimeId)
                    .ToListAsync();

                // Bu animeleri izleyen kullanıcıların başka izlediği animeleri bul
                var recommendedAnimeIds = await context.RankedItems
                    .AsNoTracking()
                    .Include(i => i.Tier)
                    .ThenInclude(t => t.AnimeList)
                    .ThenInclude(al => al.AppUser)
                    .Where(i => similarUsers.Contains(i.AnimeMalId) && !userAnimeIds.Contains(i.AnimeMalId))
                    .GroupBy(i => i.AnimeMalId)
                    .Select(g => new { AnimeId = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .Take(limit)
                    .Select(x => x.AnimeId)
                    .ToListAsync();

                // Jikan'dan anime detaylarını çek
                var recommendations = new List<RecommendationDto>();
                foreach (var animeId in recommendedAnimeIds)
                {
                    var details = await JikanService.GetAnimeDetails(animeId, httpClientFactory);
                    if (details != null)
                    {
                        var matchCount = await context.RankedItems
                            .AsNoTracking()
                            .CountAsync(i => i.AnimeMalId == animeId);

                        recommendations.Add(new RecommendationDto
                        {
                            MalId = animeId,
                            Title = details.Title,
                            ImageUrl = details.Images?.Jpg?.ImageUrl ?? string.Empty,
                            Score = details.Score,
                            Reason = $"{matchCount} kullanıcı bu animenin listesinde",
                            MatchCount = matchCount
                        });
                    }

                    await Task.Delay(500);
                }

                response.Response = recommendations;
                response.SetUserID(userId);
                return response.GenerateSuccess("Öneriler başarıyla getirildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(13003, $"Öneri getirme hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> GetTrendingLists(ApplicationContext context, int page = 1, int limit = 20)
        {
            BaseResponse response = new();

            try
            {
                // Trending skoru: (LikeCount * 2) + ViewCount + (CommentCount * 1.5) - (Gün sayısı * 0.1)
                // Son 7 gün içindeki aktiviteye daha fazla ağırlık ver
                var sevenDaysAgo = DateTime.Now.AddDays(-7);

                var trendingLists = await context.AnimeLists
                    .AsNoTracking()
                    .Include(l => l.AppUser)
                    .Include(l => l.Comments)
                    .Where(l => l.IsPublic)
                    .Select(l => new TrendingListDto
                    {
                        Id = l.Id,
                        Title = l.Title,
                        AuthorUsername = l.AppUser.UserName,
                        ViewCount = l.ViewCount,
                        LikeCount = l.LikeCount,
                        CommentCount = l.Comments.Count,
                        CreatedAt = l.CreatedAt,
                        TrendingScore = (l.LikeCount * 2.0) + l.ViewCount + (l.Comments.Count * 1.5) -
                                       ((DateTime.Now - l.CreatedAt).TotalDays * 0.1)
                    })
                    .OrderByDescending(l => l.TrendingScore)
                    .Skip((page - 1) * limit)
                    .Take(limit)
                    .ToListAsync();

                var totalCount = await context.AnimeLists.CountAsync(l => l.IsPublic);

                response.Response = new
                {
                    Lists = trendingLists,
                    TotalCount = totalCount,
                    Page = page,
                    TotalPages = (int)Math.Ceiling(totalCount / (double)limit)
                };

                return response.GenerateSuccess("Trending listeler başarıyla getirildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(13004, $"Trending listeler getirme hatası: {ex.Message}");
            }
        }
    }
}

