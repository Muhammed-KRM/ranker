using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;

namespace KeremProject1backend.Operations
{
    public static class MalIntegrationOperations
    {
        private static string GenerateCodeVerifier()
        {
            using var rng = RandomNumberGenerator.Create();
            var bytes = new byte[32];
            rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes)
                .Replace("=", "").Replace("+", "-").Replace("/", "_");
        }

        public static BaseResponse GetAuthUrl(IConfiguration config)
        {
            BaseResponse response = new();

            try
            {
                var codeVerifier = GenerateCodeVerifier();

                var authUrl = $"{config["MalSettings:AuthUrl"]}" +
                              $"?response_type=code" +
                              $"&client_id={config["MalSettings:ClientId"]}" +
                              $"&redirect_uri={config["MalSettings:RedirectUri"]}" +
                              $"&code_challenge={codeVerifier}" +
                              $"&code_challenge_method=plain" +
                              $"&state={codeVerifier}";

                var data = new MalAuthUrlResponse
                {
                    AuthUrl = authUrl,
                    CodeVerifier = codeVerifier
                };

                response.Response = data;
                return response.GenerateSuccess("MAL Auth URL oluşturuldu.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(2001, $"URL oluşturulurken hata: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> HandleCallback(MalCallbackRequest request, ClaimsPrincipal session, ApplicationContext context, IHttpClientFactory factory, IConfiguration config)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);
                string codeVerifier = request.State;

                var tokenData = await MalOauthService.GetAccessToken(request.Code, codeVerifier, factory, config);
                if (tokenData == null)
                    return response.GenerateError(2002, "MAL'dan token alınamadı. Kod geçersiz veya süresi dolmuş olabilir.");

                var user = await context.AppUsers.FindAsync(userId);
                if (user == null)
                    return response.GenerateError(1004, "Kullanıcı bulunamadı.");

                // MAL'dan kullanıcı adını çek
                var userProfile = await MalOauthService.GetUserProfile(tokenData.AccessToken, factory);

                // Token'ları veritabanına kaydet
                user.MalAccessToken = tokenData.AccessToken;
                user.MalRefreshToken = tokenData.RefreshToken;
                user.MalTokenExpires = DateTime.UtcNow.AddSeconds(tokenData.ExpiresIn);
                user.MalUsername = userProfile?.Name;

                await context.SaveChangesAsync();

                return response.GenerateSuccess("MAL hesabı başarıyla bağlandı.");
            }
            catch (Exception ex)
            {
                return response.GenerateError(2003, $"Callback hatası: {ex.Message}");
            }
        }

        public static async Task<BaseResponse> GetMyAnimeList(ClaimsPrincipal session, ApplicationContext context, IHttpClientFactory factory, IConfiguration config)
        {
            BaseResponse response = new();

            try
            {
                int userId = SessionService.GetUserId(session);
                var user = await context.AppUsers.FindAsync(userId);

                if (user == null)
                    return response.GenerateError(2004, "Kullanıcı bulunamadı.");

                MalAnimeListResponse? animeList = null;
                string source = "";

                // 1. Aşama: OAuth API'yi dene (eğer token varsa)
                if (!string.IsNullOrEmpty(user.MalAccessToken))
                {
                    try
                    {
                        // Token süresi dolmuşsa yenile
                        if (user.MalTokenExpires.HasValue && user.MalTokenExpires.Value < DateTime.UtcNow)
                        {
                            var newTokenData = await MalOauthService.RefreshAccessToken(user.MalRefreshToken ?? string.Empty, factory, config);
                            if (newTokenData != null)
                            {
                                user.MalAccessToken = newTokenData.AccessToken;
                                user.MalRefreshToken = newTokenData.RefreshToken;
                                user.MalTokenExpires = DateTime.UtcNow.AddSeconds(newTokenData.ExpiresIn);
                                await context.SaveChangesAsync();
                            }
                        }

                        animeList = await MalOauthService.GetUserAnimeList(user.MalAccessToken ?? string.Empty, factory);
                        if (animeList != null && animeList.Data != null && animeList.Data.Any())
                        {
                            source = "OAuth API";
                        }
                    }
                    catch (Exception)
                    {
                        // OAuth başarısız, devam et
                    }
                }

                // 2. Aşama: load.json'ı dene (OAuth başarısızsa veya token yoksa)
                if (animeList == null || animeList.Data == null || !animeList.Data.Any())
                {
                    string? username = user.MalUsername;
                    
                    // Eğer username yoksa, OAuth'dan çekmeyi dene
                    if (string.IsNullOrEmpty(username) && !string.IsNullOrEmpty(user.MalAccessToken))
                    {
                        try
                        {
                            var profile = await MalOauthService.GetUserProfile(user.MalAccessToken, factory);
                            if (profile != null)
                            {
                                username = profile.Name;
                                user.MalUsername = username;
                                await context.SaveChangesAsync();
                            }
                        }
                        catch (Exception)
                        {
                            // Profile çekilemedi
                        }
                    }

                    if (!string.IsNullOrEmpty(username))
                    {
                        try
                        {
                            animeList = await MalOauthService.GetUserAnimeListFromLoadJson(username, factory, status: 2);
                            if (animeList != null && animeList.Data != null && animeList.Data.Any())
                            {
                                source = "load.json";
                            }
                        }
                        catch (Exception)
                        {
                            // load.json başarısız
                        }
                    }
                }

                if (animeList == null || animeList.Data == null || !animeList.Data.Any())
                    return response.GenerateError(2005, "MAL listesi çekilemedi. OAuth ve load.json yöntemleri başarısız oldu.");

                response.Response = animeList;
                return response.GenerateSuccess($"Liste çekildi ({source}).");
            }
            catch (Exception ex)
            {
                return response.GenerateError(2006, $"Liste çekme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Username ile direkt load.json'dan liste çeker (OAuth gerektirmez)
        /// </summary>
        public static async Task<BaseResponse> GetAnimeListByUsername(string username, IHttpClientFactory factory, int status = 2)
        {
            BaseResponse response = new();

            try
            {
                if (string.IsNullOrWhiteSpace(username))
                    return response.GenerateError(2008, "Kullanıcı adı boş olamaz.");

                var animeList = await MalOauthService.GetUserAnimeListFromLoadJson(username, factory, status);
                if (animeList == null || animeList.Data == null || !animeList.Data.Any())
                    return response.GenerateError(2009, $"'{username}' kullanıcısının listesi çekilemedi veya liste boş.");

                response.Response = animeList;
                return response.GenerateSuccess($"Liste başarıyla çekildi (load.json).");
            }
            catch (Exception ex)
            {
                return response.GenerateError(2010, $"Liste çekme hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Username ile detaylı load.json'dan liste çeker (tüm alanlar dahil)
        /// </summary>
        public static async Task<BaseResponse> GetAdvancedAnimeListByUsername(string username, IHttpClientFactory factory, int status = 2)
        {
            BaseResponse response = new();

            try
            {
                if (string.IsNullOrWhiteSpace(username))
                    return response.GenerateError(2011, "Kullanıcı adı boş olamaz.");

                var animeList = await MalOauthService.GetAdvancedAnimeListFromLoadJson(username, factory, status);
                if (animeList == null || animeList.Data == null || !animeList.Data.Any())
                    return response.GenerateError(2012, $"'{username}' kullanıcısının detaylı listesi çekilemedi veya liste boş.");

                response.Response = animeList;
                return response.GenerateSuccess($"Detaylı liste başarıyla çekildi (load.json).");
            }
            catch (Exception ex)
            {
                return response.GenerateError(2013, $"Detaylı liste çekme hatası: {ex.Message}");
            }
        }
    }
}
