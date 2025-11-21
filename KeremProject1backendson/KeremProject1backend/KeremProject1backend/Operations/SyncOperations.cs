using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace KeremProject1backend.Operations
{
    public static class SyncOperations
    {
        public static async Task<BaseResponse> SyncMalList(SyncMalListRequest request, ClaimsPrincipal session, ApplicationContext context, IHttpClientFactory httpClientFactory, IConfiguration config)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                // Listeyi bul
                var list = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == request.ListId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(15001, "Liste bulunamadı veya bu liste üzerinde yetkiniz yok.");

                // MAL listesini çek
                var malListResponse = await MalIntegrationOperations.GetMyAnimeList(session, context, httpClientFactory, config);
                if (malListResponse.Errored || malListResponse.Response == null)
                    return response.GenerateError(15002, "MAL listesi alınamadı.");

                var malList = malListResponse.Response as MalAnimeListResponse;
                if (malList?.Data == null || !malList.Data.Any())
                    return response.GenerateError(15003, "MAL listesinde anime bulunamadı.");

                // Mevcut item'ları temizle (eğer replace isteniyorsa)
                if (request.ReplaceExisting)
                {
                    foreach (var tier in list.Tiers)
                    {
                        context.RankedItems.RemoveRange(tier.Items);
                    }
                }

                // MAL'dan gelen animeleri listeye ekle
                var completedAnimes = malList.Data
                    .Where(d => d.ListStatus.Status == "completed")
                    .OrderByDescending(d => d.ListStatus.Score)
                    .ThenBy(d => d.Node.Title)
                    .ToList();

                // Ranked modu için tek tier'a ekle
                if (list.Mode == ListMode.Ranked)
                {
                    var rankedTier = list.Tiers.FirstOrDefault();
                    if (rankedTier == null)
                    {
                        rankedTier = new Tier { Title = "Ranked", Color = "#FFFFFF", Order = 0 };
                        list.Tiers.Add(rankedTier);
                    }

                    int rank = 1;
                    foreach (var anime in completedAnimes)
                    {
                        // Zaten var mı kontrol et
                        if (!request.ReplaceExisting && rankedTier.Items.Any(i => i.AnimeMalId == anime.Node.Id))
                            continue;

                        rankedTier.Items.Add(new RankedItem
                        {
                            AnimeMalId = anime.Node.Id,
                            RankInTier = rank++
                        });
                    }
                }
                // Tiered/Fusion modu için puana göre tier'lara dağıt
                else
                {
                    var scoreGroups = completedAnimes
                        .Where(a => a.ListStatus.Score > 0)
                        .GroupBy(a => a.ListStatus.Score)
                        .OrderByDescending(g => g.Key)
                        .ToList();

                    int tierOrder = 0;
                    foreach (var scoreGroup in scoreGroups)
                    {
                        var tier = list.Tiers.FirstOrDefault(t => t.Order == tierOrder);
                        if (tier == null)
                        {
                            tier = new Tier
                            {
                                Title = $"{scoreGroup.Key} Puan",
                                Color = GetColorForScore(scoreGroup.Key),
                                Order = tierOrder
                            };
                            list.Tiers.Add(tier);
                        }

                        int rank = 1;
                        foreach (var anime in scoreGroup.OrderBy(a => a.Node.Title))
                        {
                            if (!request.ReplaceExisting && tier.Items.Any(i => i.AnimeMalId == anime.Node.Id))
                                continue;

                            tier.Items.Add(new RankedItem
                            {
                                AnimeMalId = anime.Node.Id,
                                RankInTier = rank++
                            });
                        }

                        tierOrder++;
                    }
                }

                list.ModTime = DateTime.Now;
                await context.SaveChangesAsync();

                response.Response = new { UpdatedItemCount = completedAnimes.Count };
                response.SetUserID(userId);
                return response.GenerateSuccess("MAL listesi başarıyla senkronize edildi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(15004, $"Senkronizasyon hatası: {ex.Message}");
            }
        }

        private static string GetColorForScore(int score)
        {
            return score switch
            {
                10 => "#FF7F7F",
                9 => "#FFBF7F",
                8 => "#FFFF7F",
                7 => "#BFFF7F",
                6 => "#7FFFFF",
                _ => "#BF7FFF"
            };
        }
    }
}

