using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace KeremProject1backend.Operations
{
    public static class CopyOperations
    {
        public static async Task<BaseResponse> CopyList(CopyListRequest request, ClaimsPrincipal session, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                // Kaynak listeyi bul
                var sourceList = await context.AnimeLists
                    .Include(l => l.Tiers)
                    .ThenInclude(t => t.Items)
                    .FirstOrDefaultAsync(l => l.Id == request.SourceListId && l.IsPublic);

                if (sourceList == null)
                    return response.GenerateError(14001, "Liste bulunamadı veya paylaşıma kapalı.");

                // Yeni liste oluştur
                var newList = new AnimeList
                {
                    Title = request.NewTitle,
                    Mode = sourceList.Mode,
                    AppUserId = userId,
                    IsPublic = false, // Kopya varsayılan olarak private
                    CreatedAt = DateTime.Now,
                    ModTime = DateTime.Now
                };

                // Tier'ları ve item'ları kopyala
                foreach (var tier in sourceList.Tiers.OrderBy(t => t.Order))
                {
                    var newTier = new Tier
                    {
                        Title = tier.Title,
                        Color = tier.Color,
                        Order = tier.Order,
                        Items = tier.Items.Select(item => new RankedItem
                        {
                            AnimeMalId = item.AnimeMalId,
                            RankInTier = item.RankInTier
                        }).ToList()
                    };
                    newList.Tiers.Add(newTier);
                }

                await context.AnimeLists.AddAsync(newList);
                await context.SaveChangesAsync();

                response.Response = new { ListId = newList.Id, Title = newList.Title };
                response.SetUserID(userId);
                return response.GenerateSuccess("Liste başarıyla kopyalandı.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(14002, $"Liste kopyalama hatası: {ex.Message}");
            }
        }
    }
}

