using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;
using System.Text;

namespace KeremProject1backend.Operations
{
    public static class ExportOperations
    {
        public static async Task<BaseResponse> ExportListAsImage(int listId, ClaimsPrincipal session, ApplicationContext context, IHttpClientFactory httpClientFactory, IConfiguration? config = null)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);

                var list = await context.AnimeLists
                    .AsNoTracking()
                    .Include(l => l.Tiers.OrderBy(t => t.Order))
                    .ThenInclude(t => t.Items.OrderBy(i => i.RankInTier))
                    .FirstOrDefaultAsync(l => l.Id == listId && l.AppUserId == userId);

                if (list == null)
                    return response.GenerateError(11001, "Liste bulunamadı.");

                // Tüm anime ID'lerini topla (optimizasyon için toplu çekme)
                var allAnimeIds = list.Tiers
                    .SelectMany(t => t.Items)
                    .Select(i => i.AnimeMalId)
                    .Distinct()
                    .ToList();

                // Anime detaylarını toplu olarak cache'den veya API'den çek (ÇOK HIZLI!)
                var animeDetails = await AnimeCacheService.GetAnimeDetailsBatch(
                    allAnimeIds,
                    context,
                    httpClientFactory,
                    config);

                // Liste verilerini hazırla
                var exportData = new
                {
                    Title = list.Title,
                    Mode = list.Mode.ToString(),
                    Tiers = new List<object>()
                };

                foreach (var tier in list.Tiers.OrderBy(t => t.Order))
                {
                    var tierData = new
                    {
                        Title = tier.Title,
                        Color = tier.Color,
                        Order = tier.Order,
                        Items = new List<object>()
                    };

                    foreach (var item in tier.Items.OrderBy(i => i.RankInTier))
                    {
                        var details = animeDetails.GetValueOrDefault(item.AnimeMalId,
                            (Title: $"Anime {item.AnimeMalId}", ImageUrl: string.Empty));

                        tierData.Items.Add(new
                        {
                            Title = details.Title,
                            ImageUrl = details.ImageUrl,
                            RankInTier = item.RankInTier
                        });
                    }

                    exportData.Tiers.Add(tierData);
                }

                // NOT: Gerçek görsel oluşturma frontend'de veya bir görsel işleme servisinde yapılmalı
                // Backend sadece veriyi hazırlar ve base64 olarak döndürebilir
                // Şimdilik JSON formatında döndürüyoruz, frontend görseli oluşturacak

                var exportResponse = new ExportImageResponse
                {
                    ImageBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(exportData))),
                    ImageUrl = $"https://yourdomain.com/api/export/image/{listId}" // Frontend'de görsel oluşturulacak URL
                };

                response.Response = exportResponse;
                response.SetUserID(userId);
                return response.GenerateSuccess("Export verisi hazırlandı. (Frontend'de görsel oluşturulacak)");
            }
            catch (Exception ex)
            {
                return response.GenerateError(11002, $"Export hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> GetEmbedCode(int listId, ApplicationContext context)
        {
            BaseResponse response = new();

            try
            {
                var list = await context.AnimeLists
                    .AsNoTracking()
                    .FirstOrDefaultAsync(l => l.Id == listId && l.IsPublic);

                if (list == null || string.IsNullOrEmpty(list.ShareToken))
                    return response.GenerateError(11003, "Liste bulunamadı veya paylaşıma kapalı.");

                var embedUrl = $"https://yourdomain.com/embed/{list.ShareToken}";
                var embedCode = $@"<iframe src=""{embedUrl}"" width=""800"" height=""600"" frameborder=""0""></iframe>";

                var embedResponse = new EmbedCodeResponse
                {
                    EmbedCode = embedCode,
                    EmbedUrl = embedUrl
                };

                response.Response = embedResponse;
                return response.GenerateSuccess("Embed kodu oluşturuldu.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(11004, $"Embed kodu oluşturma hatası: {ex.Message}");
            }
        }
    }
}

