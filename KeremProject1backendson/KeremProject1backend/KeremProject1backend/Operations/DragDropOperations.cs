using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace KeremProject1backend.Operations
{
    public static class DragDropOperations
    {
        public static async Task<BaseResponse> MoveItem(MoveItemRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                // Item'ı bul
                var item = await context.RankedItems
                    .Include(i => i.Tier)
                    .ThenInclude(t => t.AnimeList)
                    .FirstOrDefaultAsync(i => i.Id == request.ItemId);

                if (item == null)
                    return response.GenerateError(10001, "Item bulunamadı.");

                // Liste sahibi kontrolü
                if (item.Tier.AnimeList.AppUserId != userId)
                    return response.GenerateError(10002, "Bu liste üzerinde yetkiniz yok.");

                // Target tier'ı bul
                var targetTier = await context.Tiers
                    .Include(t => t.AnimeList)
                    .FirstOrDefaultAsync(t => t.Id == request.TargetTierId);

                if (targetTier == null)
                    return response.GenerateError(10003, "Hedef tier bulunamadı.");

                // Aynı liste içinde mi kontrol et
                if (item.Tier.AnimeListId != targetTier.AnimeListId)
                    return response.GenerateError(10004, "Item farklı bir listeye taşınamaz.");

                var oldTierId = item.TierId;
                var oldRank = item.RankInTier;

                // Eski tier'daki diğer item'ların sıralamasını güncelle
                if (oldTierId != request.TargetTierId)
                {
                    var oldTierItems = await context.RankedItems
                        .Where(i => i.TierId == oldTierId && i.RankInTier > oldRank)
                        .ToListAsync();

                    foreach (var oldItem in oldTierItems)
                    {
                        oldItem.RankInTier--;
                    }
                }

                // Yeni tier'daki item'ların sıralamasını güncelle
                var targetTierItems = await context.RankedItems
                    .Where(i => i.TierId == request.TargetTierId && i.RankInTier >= request.NewRankInTier)
                    .ToListAsync();

                foreach (var targetItem in targetTierItems)
                {
                    if (targetItem.Id != request.ItemId)
                        targetItem.RankInTier++;
                }

                // Item'ı yeni tier'a taşı
                item.TierId = request.TargetTierId;
                item.RankInTier = request.NewRankInTier;

                // Liste mod zamanını güncelle
                var list = await context.AnimeLists.FindAsync(item.Tier.AnimeListId);
                if (list != null)
                {
                    list.ModTime = DateTime.Now;
                }

                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Item başarıyla taşındı.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(10005, $"Item taşıma hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> ReorderItems(ReorderItemsRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                // Tier'ı bul ve sahip kontrolü
                var tier = await context.Tiers
                    .Include(t => t.AnimeList)
                    .FirstOrDefaultAsync(t => t.Id == request.TierId);

                if (tier == null)
                    return response.GenerateError(10006, "Tier bulunamadı.");

                if (tier.AnimeList.AppUserId != userId)
                    return response.GenerateError(10007, "Bu tier üzerinde yetkiniz yok.");

                // Tüm item'ların sıralamasını güncelle
                foreach (var itemOrder in request.Items)
                {
                    var item = await context.RankedItems
                        .FirstOrDefaultAsync(i => i.Id == itemOrder.ItemId && i.TierId == request.TierId);

                    if (item != null)
                    {
                        item.RankInTier = itemOrder.RankInTier;
                    }
                }

                // Liste mod zamanını güncelle
                var list = await context.AnimeLists.FindAsync(tier.AnimeListId);
                if (list != null)
                {
                    list.ModTime = DateTime.Now;
                }

                await context.SaveChangesAsync();

                response.SetUserID(userId);
                return response.GenerateSuccess("Item sıralaması başarıyla güncellendi.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(10008, $"Sıralama güncelleme hatası: {ex.Message}");
            }
        }
    }
}

