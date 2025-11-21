using KeremProject1backend.Models.Responses;
using System.Net.Http.Json;
using System.Text.Json;

namespace KeremProject1backend.Services
{
    public static class MalOauthService
    {
        public static async Task<MalTokenResponse?> GetAccessToken(string code, string codeVerifier, IHttpClientFactory factory, IConfiguration config)
        {
            var client = factory.CreateClient("MAL_OAuth");
            var tokenUrl = config["MalSettings:TokenUrl"];

            var requestBody = new Dictionary<string, string>
            {
                { "client_id", config["MalSettings:ClientId"] ?? string.Empty },
                { "client_secret", config["MalSettings:ClientSecret"] ?? string.Empty },
                { "grant_type", "authorization_code" },
                { "code", code },
                { "redirect_uri", config["MalSettings:RedirectUri"] ?? string.Empty },
                { "code_verifier", codeVerifier }
            };

            var response = await client.PostAsync(tokenUrl, new FormUrlEncodedContent(requestBody));
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<MalTokenResponse>();
        }

        public static async Task<MalTokenResponse?> RefreshAccessToken(string refreshToken, IHttpClientFactory factory, IConfiguration config)
        {
            var client = factory.CreateClient("MAL_OAuth");
            var tokenUrl = config["MalSettings:TokenUrl"];

            var requestBody = new Dictionary<string, string>
            {
                { "client_id", config["MalSettings:ClientId"] ?? string.Empty },
                { "client_secret", config["MalSettings:ClientSecret"] ?? string.Empty },
                { "grant_type", "refresh_token" },
                { "refresh_token", refreshToken }
            };

            var response = await client.PostAsync(tokenUrl, new FormUrlEncodedContent(requestBody));
            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content.ReadFromJsonAsync<MalTokenResponse>();
        }

        public static async Task<MalAnimeListResponse?> GetUserAnimeList(string accessToken, IHttpClientFactory factory)
        {
            var client = factory.CreateClient("MAL_API");
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

            var url = "https://api.myanimelist.net/v1/users/@me/animelist?status=completed&fields=list_status&limit=1000";
            return await client.GetFromJsonAsync<MalAnimeListResponse>(url);
        }

        public static async Task<MalUserProfileDto?> GetUserProfile(string accessToken, IHttpClientFactory factory)
        {
            var client = factory.CreateClient("MAL_API");
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
            var url = "https://api.myanimelist.net/v1/users/@me";
            return await client.GetFromJsonAsync<MalUserProfileDto>(url);
        }

        /// <summary>
        /// Markdown link formatındaki URL'yi temizler: "[https://...](https://...)" -> "https://..."
        /// </summary>
        private static string CleanImageUrl(string imagePath)
        {
            if (string.IsNullOrEmpty(imagePath))
                return string.Empty;

            // Markdown link formatını temizle: "[https://...](https://...)" -> "https://..."
            if (imagePath.StartsWith("[") && imagePath.Contains("]("))
            {
                var startIndex = imagePath.IndexOf("](") + 2;
                var endIndex = imagePath.LastIndexOf(")");
                if (startIndex > 1 && endIndex > startIndex)
                {
                    return imagePath.Substring(startIndex, endIndex - startIndex);
                }
            }

            return imagePath;
        }

        /// <summary>
        /// Proxy servisleri listesi (fallback mekanizması için)
        /// </summary>
        private static readonly string[] ProxyServices = new[]
        {
            "https://api.codetabs.com/v1/proxy/?quest=",
            "https://corsproxy.io/?",
            "https://api.allorigins.win/raw?url="
        };

        /// <summary>
        /// MAL'ın load.json endpoint'inden kullanıcı listesini çeker (OAuth gerektirmez, sadece username yeterli)
        /// Önce direkt istek dener, başarısız olursa proxy kullanır
        /// </summary>
        public static async Task<MalAnimeListResponse?> GetUserAnimeListFromLoadJson(string username, IHttpClientFactory factory, int status = 2)
        {
            // Önce direkt istek dene
            var result = await TryDirectRequest(username, factory, status);
            if (result != null)
                return result;

            // Direkt istek başarısızsa proxy'ler üzerinden dene
            foreach (var proxyBaseUrl in ProxyServices)
            {
                result = await TryProxyRequest(username, factory, status, proxyBaseUrl);
                if (result != null)
                    return result;
            }

            return null;
        }

        /// <summary>
        /// Direkt MAL'a istek atar
        /// </summary>
        private static async Task<MalAnimeListResponse?> TryDirectRequest(string username, IHttpClientFactory factory, int status)
        {
            try
            {
                var client = factory.CreateClient();
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                client.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
                client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
                client.DefaultRequestHeaders.Add("Referer", $"https://myanimelist.net/animelist/{username}");
                client.DefaultRequestHeaders.Add("Origin", "https://myanimelist.net");

                return await FetchAndParseLoadJson(client, username, status, "Direct");
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Proxy üzerinden istek atar (sayfalama desteği ile)
        /// </summary>
        private static async Task<MalAnimeListResponse?> TryProxyRequest(string username, IHttpClientFactory factory, int status, string proxyBaseUrl)
        {
            try
            {
                var client = factory.CreateClient();
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                client.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");

                var allAnime = new List<MalLoadJsonItem>();
                int offset = 0;
                bool hasMore = true;

                while (hasMore)
                {
                    // Proxy URL'ini oluştur
                    var malUrl = $"https://myanimelist.net/animelist/{username}/load.json?offset={offset}&status={status}";
                    var proxyUrl = proxyBaseUrl + Uri.EscapeDataString(malUrl);

                    var response = await client.GetAsync(proxyUrl);
                    if (!response.IsSuccessStatusCode)
                    {
                        if (offset == 0)
                            return null;
                        break;
                    }

                    var jsonString = await response.Content.ReadAsStringAsync();
                    
                    // AllOrigins wrapper kontrolü
                    if (proxyBaseUrl.Contains("allorigins"))
                    {
                        var wrapper = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(jsonString);
                        if (wrapper.TryGetProperty("contents", out var contents))
                        {
                            jsonString = contents.GetString() ?? jsonString;
                        }
                    }

                    if (string.IsNullOrWhiteSpace(jsonString) || jsonString.Trim() == "[]")
                    {
                        if (offset == 0)
                            return null;
                        break;
                    }

                    var items = System.Text.Json.JsonSerializer.Deserialize<List<MalLoadJsonItem>>(jsonString);

                    if (items == null || items.Count == 0)
                    {
                        hasMore = false;
                        break;
                    }

                    allAnime.AddRange(items);

                    if (items.Count < 300)
                    {
                        hasMore = false;
                    }
                    else
                    {
                        offset += 300;
                        await Task.Delay(1000); // Proxy için biraz daha uzun bekle
                    }
                }

                if (allAnime.Count == 0)
                    return null;

                return ParseLoadJsonResponse(allAnime, status);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// load.json verisini çeker ve parse eder
        /// </summary>
        private static async Task<MalAnimeListResponse?> FetchAndParseLoadJson(HttpClient client, string username, int status, string source)
        {
            var allAnime = new List<MalLoadJsonItem>();
            int offset = 0;
            bool hasMore = true;

            while (hasMore)
            {
                var url = $"https://myanimelist.net/animelist/{username}/load.json?offset={offset}&status={status}";
                var response = await client.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                {
                    if (offset == 0)
                        return null;
                    break;
                }

                var jsonString = await response.Content.ReadAsStringAsync();
                
                if (string.IsNullOrWhiteSpace(jsonString) || jsonString.Trim() == "[]")
                {
                    if (offset == 0)
                        return null;
                    break;
                }

                var items = System.Text.Json.JsonSerializer.Deserialize<List<MalLoadJsonItem>>(jsonString);

                if (items == null || items.Count == 0)
                {
                    hasMore = false;
                    break;
                }

                allAnime.AddRange(items);

                if (items.Count < 300)
                {
                    hasMore = false;
                }
                else
                {
                    offset += 300;
                    await Task.Delay(500);
                }
            }

            if (allAnime.Count == 0)
                return null;

            return ParseLoadJsonResponse(allAnime, status);
        }

        /// <summary>
        /// JSON string'i parse eder
        /// </summary>
        private static MalAnimeListResponse? ParseLoadJsonResponse(string jsonString, int status)
        {
            if (string.IsNullOrWhiteSpace(jsonString) || jsonString.Trim() == "[]")
                return null;

            var items = System.Text.Json.JsonSerializer.Deserialize<List<MalLoadJsonItem>>(jsonString);
            if (items == null || items.Count == 0)
                return null;

            return ParseLoadJsonResponse(items, status);
        }

        /// <summary>
        /// MalLoadJsonItem listesini MalAnimeListResponse'a dönüştürür
        /// </summary>
        private static MalAnimeListResponse ParseLoadJsonResponse(List<MalLoadJsonItem> allAnime, int status)
        {
            return new MalAnimeListResponse
            {
                Data = allAnime.Select(item => new MalAnimeNode
                {
                    Node = new MalAnime
                    {
                        Id = item.AnimeId,
                        Title = item.GetAnimeTitle(), // anime_title'ı string'e çevir
                        MainPicture = new MalPicture
                        {
                            Medium = CleanImageUrl(item.AnimeImagePath),
                            Large = CleanImageUrl(item.AnimeImagePath)
                        }
                    },
                    ListStatus = new MalListStatus
                    {
                        Status = status == 2 ? "completed" : 
                                status == 1 ? "watching" : 
                                status == 3 ? "on_hold" : 
                                status == 4 ? "dropped" : "plan_to_watch",
                        Score = item.Score
                    }
                }).ToList()
            };
        }

        /// <summary>
        /// Detaylı load.json verisini çeker (tüm alanlar dahil)
        /// </summary>
        public static async Task<MalAdvancedAnimeListResponse?> GetAdvancedAnimeListFromLoadJson(string username, IHttpClientFactory factory, int status = 2)
        {
            // Önce direkt istek dene
            var result = await TryDirectRequestAdvanced(username, factory, status);
            if (result != null)
                return result;

            // Direkt istek başarısızsa proxy'ler üzerinden dene
            foreach (var proxyBaseUrl in ProxyServices)
            {
                result = await TryProxyRequestAdvanced(username, factory, status, proxyBaseUrl);
                if (result != null)
                    return result;
            }

            return null;
        }

        /// <summary>
        /// Direkt MAL'a istek atar (detaylı versiyon)
        /// </summary>
        private static async Task<MalAdvancedAnimeListResponse?> TryDirectRequestAdvanced(string username, IHttpClientFactory factory, int status)
        {
            try
            {
                var client = factory.CreateClient();
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                client.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
                client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
                client.DefaultRequestHeaders.Add("Referer", $"https://myanimelist.net/animelist/{username}");
                client.DefaultRequestHeaders.Add("Origin", "https://myanimelist.net");

                return await FetchAndParseAdvancedLoadJson(client, username, status);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Proxy üzerinden istek atar (detaylı versiyon, sayfalama desteği ile)
        /// </summary>
        private static async Task<MalAdvancedAnimeListResponse?> TryProxyRequestAdvanced(string username, IHttpClientFactory factory, int status, string proxyBaseUrl)
        {
            try
            {
                var client = factory.CreateClient();
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                client.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");

                var allAnime = new List<MalAdvancedAnimeItem>();
                int offset = 0;
                bool hasMore = true;

                while (hasMore)
                {
                    var malUrl = $"https://myanimelist.net/animelist/{username}/load.json?offset={offset}&status={status}";
                    var proxyUrl = proxyBaseUrl + Uri.EscapeDataString(malUrl);

                    var response = await client.GetAsync(proxyUrl);
                    if (!response.IsSuccessStatusCode)
                    {
                        if (offset == 0)
                            return null;
                        break;
                    }

                    var jsonString = await response.Content.ReadAsStringAsync();
                    
                    // AllOrigins wrapper kontrolü
                    if (proxyBaseUrl.Contains("allorigins"))
                    {
                        var wrapper = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(jsonString);
                        if (wrapper.TryGetProperty("contents", out var contents))
                        {
                            jsonString = contents.GetString() ?? jsonString;
                        }
                    }

                    if (string.IsNullOrWhiteSpace(jsonString) || jsonString.Trim() == "[]")
                    {
                        if (offset == 0)
                            return null;
                        break;
                    }

                    var items = System.Text.Json.JsonSerializer.Deserialize<List<MalAdvancedAnimeItem>>(jsonString);

                    if (items == null || items.Count == 0)
                    {
                        hasMore = false;
                        break;
                    }

                    allAnime.AddRange(items);

                    if (items.Count < 300)
                    {
                        hasMore = false;
                    }
                    else
                    {
                        offset += 300;
                        await Task.Delay(1000);
                    }
                }

                if (allAnime.Count == 0)
                    return null;

                return new MalAdvancedAnimeListResponse { Data = allAnime };
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Detaylı load.json verisini çeker ve parse eder
        /// </summary>
        private static async Task<MalAdvancedAnimeListResponse?> FetchAndParseAdvancedLoadJson(HttpClient client, string username, int status)
        {
            var allAnime = new List<MalAdvancedAnimeItem>();
            int offset = 0;
            bool hasMore = true;

            while (hasMore)
            {
                var url = $"https://myanimelist.net/animelist/{username}/load.json?offset={offset}&status={status}";
                var response = await client.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                {
                    if (offset == 0)
                        return null;
                    break;
                }

                var jsonString = await response.Content.ReadAsStringAsync();
                
                if (string.IsNullOrWhiteSpace(jsonString) || jsonString.Trim() == "[]")
                {
                    if (offset == 0)
                        return null;
                    break;
                }

                var items = System.Text.Json.JsonSerializer.Deserialize<List<MalAdvancedAnimeItem>>(jsonString);

                if (items == null || items.Count == 0)
                {
                    hasMore = false;
                    break;
                }

                allAnime.AddRange(items);

                if (items.Count < 300)
                {
                    hasMore = false;
                }
                else
                {
                    offset += 300;
                    await Task.Delay(500);
                }
            }

            if (allAnime.Count == 0)
                return null;

            return new MalAdvancedAnimeListResponse { Data = allAnime };
        }
    }
}
