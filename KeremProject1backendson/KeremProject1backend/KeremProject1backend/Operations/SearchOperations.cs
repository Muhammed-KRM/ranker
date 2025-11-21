using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Services;
using System.Net.Http.Json;
using System.Text.Json;

namespace KeremProject1backend.Operations
{
    public static class SearchOperations
    {
        /// <summary>
        /// Öncelikle MAL API v2 ile anime araması yapar, MAL başarısız olursa Jikan'a fallback yapar.
        /// MAL tarafındaki hatayı da açık şekilde döndürür (debug için).
        /// </summary>
        public static async Task<BaseResponse> SearchAnime(SearchAnimeRequest request, IHttpClientFactory httpClientFactory, IConfiguration? config = null)
        {
            BaseResponse response = new();

            try
            {
                // 1) MAL API v2 dene (Client ID varsa)
                if (config != null)
                {
                    var clientId = config["MalSettings:ClientId"];
                    if (!string.IsNullOrEmpty(clientId) && clientId != "SENIN_MAL_CLIENT_ID_N")
                    {
                        var malResult = await TryMalApiV2Search(request, httpClientFactory, config);
                        if (malResult != null)
                        {
                            // Eğer MAL API v2 başarılıysa direkt onu döndür
                            if (!malResult.Errored)
                                return malResult;

                            // MAL API v2 hata döndürdüyse, bu hatayı kullanıcıya yansıt (fallback YOK)
                            // Böylece gerçek hata kodunu ve mesajını görebiliriz (örn: 401, 403, 429 vs.)
                            return malResult;
                        }
                    }
                }

                // 2) Client ID yoksa veya TryMalApiV2Search beklenmedik şekilde null dönerse Jikan'a fallback
                return await TryJikanSearch(request, httpClientFactory);
            }
            catch (Exception ex)
            {
                return response.GenerateError(6002, $"Arama hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// MAL API v2 ile arama yapar
        /// </summary>
        private static async Task<BaseResponse?> TryMalApiV2Search(SearchAnimeRequest request, IHttpClientFactory httpClientFactory, IConfiguration config)
        {
            try
            {
                var clientId = config["MalSettings:ClientId"];
                if (string.IsNullOrEmpty(clientId) || clientId == "SENIN_MAL_CLIENT_ID_N")
                    return null; // Client ID yoksa Jikan'a geç

                var client = httpClientFactory.CreateClient();
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("X-MAL-CLIENT-ID", clientId);

                // Query parametrelerini oluştur
                var queryParams = new List<string>();
                
                if (!string.IsNullOrEmpty(request.Query))
                    queryParams.Add($"q={Uri.EscapeDataString(request.Query)}");
                
                // Limit (max 100)
                int limit = Math.Min(request.Limit > 0 ? request.Limit : 25, 100);
                queryParams.Add($"limit={limit}");
                
                // Offset (sayfalama için)
                int offset = (request.Page > 0 ? request.Page - 1 : 0) * limit;
                queryParams.Add($"offset={offset}");

                // Fields - ihtiyacımız olan alanları belirt (MAL API v2 dokümantasyonuna göre)
                queryParams.Add("fields=id,title,main_picture,start_date,end_date,synopsis,mean,genres,alternative_titles");

                var queryString = string.Join("&", queryParams);
                var url = $"https://api.myanimelist.net/v2/anime?{queryString}";

                var httpResponse = await client.GetAsync(url);

                // MAL API v2 HTTP hata kodu döndürürse, ayrıntılı bir mesaj üret
                if (!httpResponse.IsSuccessStatusCode)
                {
                    var errorBody = await httpResponse.Content.ReadAsStringAsync();

                    BaseResponse errorResponse = new();
                    var statusCode = (int)httpResponse.StatusCode;
                    var reason = httpResponse.ReasonPhrase ?? string.Empty;

                    // Body çok uzun olursa kısalt
                    if (!string.IsNullOrEmpty(errorBody) && errorBody.Length > 500)
                        errorBody = errorBody.Substring(0, 500) + "...";

                    return errorResponse.GenerateError(
                        6003,
                        $"MAL API v2 hata: {statusCode} {reason}. Gönderilen URL: {url}. Response body: {errorBody}"
                    );
                }

                // MAL API v2 response'unu parse et
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var jsonDoc = System.Text.Json.JsonDocument.Parse(jsonString);
                
                if (!jsonDoc.RootElement.TryGetProperty("data", out var dataProp) || dataProp.ValueKind != System.Text.Json.JsonValueKind.Array)
                {
                    BaseResponse parseError = new();
                    return parseError.GenerateError(6004, "MAL API v2 response formatı beklenen 'data' array'ini içermiyor.");
                }

                var results = new List<SearchAnimeResultDto>();

                foreach (var item in dataProp.EnumerateArray())
                {
                    // MAL API v2 formatı: {"node": {...anime data...}}
                    if (!item.TryGetProperty("node", out var nodeProp))
                        continue;

                    // Yıl bilgisini start_date'den çıkar
                    int? year = null;
                    if (nodeProp.TryGetProperty("start_date", out var startDateProp) && startDateProp.ValueKind == System.Text.Json.JsonValueKind.String)
                    {
                        var startDate = startDateProp.GetString();
                        if (!string.IsNullOrEmpty(startDate))
                        {
                            // Format: "2017-10-23" veya "2017-10" veya "2017"
                            var dateParts = startDate.Split('-');
                            if (dateParts.Length > 0 && int.TryParse(dateParts[0], out int parsedYear))
                            {
                                year = parsedYear;
                            }
                        }
                    }

                    // Title
                    string title = string.Empty;
                    if (nodeProp.TryGetProperty("title", out var titleProp) && titleProp.ValueKind == System.Text.Json.JsonValueKind.String)
                        title = titleProp.GetString() ?? string.Empty;

                    // Image
                    string imageUrl = string.Empty;
                    if (nodeProp.TryGetProperty("main_picture", out var pictureProp))
                    {
                        if (pictureProp.TryGetProperty("medium", out var mediumProp) && mediumProp.ValueKind == System.Text.Json.JsonValueKind.String)
                            imageUrl = mediumProp.GetString() ?? string.Empty;
                        else if (pictureProp.TryGetProperty("large", out var largeProp) && largeProp.ValueKind == System.Text.Json.JsonValueKind.String)
                            imageUrl = largeProp.GetString() ?? string.Empty;
                    }

                    // Score
                    double? score = null;
                    if (nodeProp.TryGetProperty("mean", out var meanProp) && meanProp.ValueKind != System.Text.Json.JsonValueKind.Null)
                    {
                        if (meanProp.ValueKind == System.Text.Json.JsonValueKind.Number)
                            score = meanProp.GetDouble();
                    }

                    // Synopsis
                    string synopsis = string.Empty;
                    if (nodeProp.TryGetProperty("synopsis", out var synopsisProp) && synopsisProp.ValueKind == System.Text.Json.JsonValueKind.String)
                        synopsis = synopsisProp.GetString() ?? string.Empty;

                    // Genres
                    var genres = new List<string>();
                    if (nodeProp.TryGetProperty("genres", out var genresProp) && genresProp.ValueKind == System.Text.Json.JsonValueKind.Array)
                    {
                        foreach (var genre in genresProp.EnumerateArray())
                        {
                            if (genre.TryGetProperty("name", out var genreNameProp) && genreNameProp.ValueKind == System.Text.Json.JsonValueKind.String)
                            {
                                var genreName = genreNameProp.GetString();
                                if (!string.IsNullOrEmpty(genreName))
                                    genres.Add(genreName);
                            }
                        }
                    }

                    // ID
                    int malId = 0;
                    if (nodeProp.TryGetProperty("id", out var idProp) && idProp.ValueKind == System.Text.Json.JsonValueKind.Number)
                        malId = idProp.GetInt32();

                    var anime = new SearchAnimeResultDto
                    {
                        MalId = malId,
                        Title = title,
                        ImageUrl = imageUrl,
                        Score = score,
                        Year = year,
                        Synopsis = synopsis,
                        Genres = genres
                    };

                    // Filtreleme
                    bool matchesFilters = true;

                    if (!string.IsNullOrEmpty(request.Genre) && !anime.Genres.Any(g => g.Equals(request.Genre, StringComparison.OrdinalIgnoreCase)))
                        matchesFilters = false;

                    if (request.Year.HasValue && anime.Year != request.Year)
                        matchesFilters = false;

                    if (request.MinScore.HasValue && (!anime.Score.HasValue || anime.Score < request.MinScore))
                        matchesFilters = false;

                    if (request.MaxScore.HasValue && (!anime.Score.HasValue || anime.Score > request.MaxScore))
                        matchesFilters = false;

                    if (matchesFilters)
                        results.Add(anime);
                }

                // MAL API v2 zaten relevance'e göre sıralı döndürüyor, ama ekstra relevance sıralaması yapabiliriz
                // Özellikle query varsa, tam eşleşmeleri en üste al
                if (!string.IsNullOrEmpty(request.Query))
                {
                    string queryLower = request.Query.ToLower().Trim();
                    var queryWords = queryLower.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    
                    results = results.OrderByDescending(a =>
                    {
                        string titleLower = a.Title.ToLower();
                        string synopsisLower = (a.Synopsis ?? string.Empty).ToLower();
                        
                        // 1. Tam eşleşme (title == query) - En yüksek öncelik
                        if (titleLower == queryLower)
                            return 10000;
                        
                        // 2. Başlıkta query ile başlayanlar
                        if (titleLower.StartsWith(queryLower))
                            return 5000;
                        
                        // 3. Başlıkta query tam olarak içerenler (kelime sınırlarında)
                        if (titleLower.Contains($" {queryLower} ") || titleLower.StartsWith($"{queryLower} ") || titleLower.EndsWith($" {queryLower}"))
                            return 3000;
                        
                        // 4. Başlıkta query içerenler
                        if (titleLower.Contains(queryLower))
                            return 2000;
                        
                        // 5. Kelime bazında tam eşleşme (tüm kelimeler başlıkta)
                        if (queryWords.Length > 1)
                        {
                            int fullWordMatches = queryWords.Count(qw => 
                                titleLower.Contains($" {qw} ") || 
                                titleLower.StartsWith($"{qw} ") || 
                                titleLower.EndsWith($" {qw}"));
                            
                            if (fullWordMatches == queryWords.Length)
                                return 1500 + (fullWordMatches * 100);
                        }
                        
                        // 6. Kelime bazında kısmi eşleşme
                        int wordMatches = 0;
                        foreach (var qw in queryWords)
                        {
                            if (titleLower.Contains(qw))
                                wordMatches++;
                        }
                        
                        if (wordMatches > 0)
                            return 500 + (wordMatches * 50);
                        
                        // 7. Synopsis'te query geçiyorsa (düşük öncelik)
                        if (synopsisLower.Contains(queryLower))
                            return 100;
                        
                        // Eşleşme yok - MAL API v2'nin sıralamasını koru
                        return 0;
                    })
                    .ThenByDescending(a => a.Score ?? 0) // Aynı relevance'da score'a göre
                    .ThenBy(a => a.Title) // Aynı score'da alfabetik
                    .ToList();
                }
                else
                {
                    // Query yoksa score'a göre sırala
                    results = results.OrderByDescending(a => a.Score ?? 0)
                        .ThenBy(a => a.Title)
                        .ToList();
                }

                // Pagination bilgisi (MAL API v2'de paging.next varsa daha fazla sonuç var demektir)
                int totalResults = results.Count;
                bool hasMore = false;
                
                if (jsonDoc.RootElement.TryGetProperty("paging", out var pagingProp))
                {
                    if (pagingProp.TryGetProperty("next", out var nextProp) && nextProp.ValueKind == System.Text.Json.JsonValueKind.String)
                    {
                        var nextUrl = nextProp.GetString();
                        hasMore = !string.IsNullOrEmpty(nextUrl);
                    }
                }
                
                // Eğer daha fazla sayfa varsa, tahmini toplam sonuç sayısını hesapla
                if (hasMore && results.Count == limit)
                {
                    // Tam sayıyı bilmiyoruz, ama en azından mevcut sayfa + 1 olduğunu biliyoruz
                    totalResults = (request.Page * limit) + 1; // En az bu kadar
                }
                else if (!hasMore)
                {
                    totalResults = offset + results.Count;
                }

                var searchResponse = new SearchAnimeResponse
                {
                    Results = results,
                    TotalResults = totalResults,
                    Page = request.Page,
                    TotalPages = hasMore ? (int)Math.Ceiling(totalResults / (double)limit) : request.Page
                };

                BaseResponse response = new();
                response.Response = searchResponse;
                return response.GenerateSuccess("Arama başarıyla tamamlandı (MAL API v2).");
            }
            catch (Exception ex)
            {
                BaseResponse errorResponse = new();
                return errorResponse.GenerateError(6005, $"MAL API v2 exception: {ex.Message}");
            }
        }

        /// <summary>
        /// Jikan API ile arama yapar (fallback)
        /// </summary>
        private static async Task<BaseResponse> TryJikanSearch(SearchAnimeRequest request, IHttpClientFactory httpClientFactory)
        {
            BaseResponse response = new();

            try
            {
                var client = httpClientFactory.CreateClient("Jikan");
                var results = new List<SearchAnimeResultDto>();

                // Jikan API search endpoint
                var queryParams = new List<string>();
                if (!string.IsNullOrEmpty(request.Query))
                    queryParams.Add($"q={Uri.EscapeDataString(request.Query)}");
                if (request.Page > 0)
                    queryParams.Add($"page={request.Page}");
                if (request.Limit > 0)
                    queryParams.Add($"limit={request.Limit}");

                var queryString = string.Join("&", queryParams);
                var url = $"https://api.jikan.moe/v4/anime?{queryString}";

                var httpResponse = await client.GetAsync(url);
                if (!httpResponse.IsSuccessStatusCode)
                {
                    return response.GenerateError(6001, "Anime arama yapılamadı.");
                }

                var jsonResponse = await httpResponse.Content.ReadAsStringAsync();
                var jsonDoc = System.Text.Json.JsonDocument.Parse(jsonResponse);

                if (jsonDoc.RootElement.TryGetProperty("data", out var data))
                {
                    foreach (var item in data.EnumerateArray())
                    {
                        var anime = new SearchAnimeResultDto
                        {
                            MalId = item.TryGetProperty("mal_id", out var malIdProp) ? malIdProp.GetInt32() : 0,
                            Title = item.TryGetProperty("title", out var titleProp) ? titleProp.GetString() ?? string.Empty : string.Empty,
                            Synopsis = item.TryGetProperty("synopsis", out var synopsisProp) ? synopsisProp.GetString() ?? string.Empty : string.Empty,
                            Score = item.TryGetProperty("score", out var scoreProp) && scoreProp.ValueKind != System.Text.Json.JsonValueKind.Null 
                                ? scoreProp.GetDouble() : null,
                            Year = item.TryGetProperty("year", out var yearProp) && yearProp.ValueKind != System.Text.Json.JsonValueKind.Null 
                                ? yearProp.GetInt32() : null
                        };

                        // Image
                        if (item.TryGetProperty("images", out var imagesProp) &&
                            imagesProp.TryGetProperty("jpg", out var jpgProp) &&
                            jpgProp.TryGetProperty("image_url", out var imgUrlProp))
                        {
                            anime.ImageUrl = imgUrlProp.GetString() ?? string.Empty;
                        }

                        // Genres
                        if (item.TryGetProperty("genres", out var genresProp))
                        {
                            foreach (var genre in genresProp.EnumerateArray())
                            {
                                if (genre.TryGetProperty("name", out var genreName))
                                {
                                    anime.Genres.Add(genreName.GetString() ?? string.Empty);
                                }
                            }
                        }

                        // Filtreleme
                        bool matchesFilters = true;

                        if (!string.IsNullOrEmpty(request.Genre) && !anime.Genres.Any(g => g.Equals(request.Genre, StringComparison.OrdinalIgnoreCase)))
                            matchesFilters = false;

                        if (request.Year.HasValue && anime.Year != request.Year)
                            matchesFilters = false;

                        if (request.MinScore.HasValue && (!anime.Score.HasValue || anime.Score < request.MinScore))
                            matchesFilters = false;

                        if (request.MaxScore.HasValue && (!anime.Score.HasValue || anime.Score > request.MaxScore))
                            matchesFilters = false;

                        if (matchesFilters)
                            results.Add(anime);
                    }
                }

                // Query'ye göre geliştirilmiş relevance sıralaması yap
                if (!string.IsNullOrEmpty(request.Query))
                {
                    string queryLower = request.Query.ToLower().Trim();
                    var queryWords = queryLower.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    
                    results = results.OrderByDescending(a =>
                    {
                        string titleLower = a.Title.ToLower();
                        string synopsisLower = (a.Synopsis ?? string.Empty).ToLower();
                        
                        // 1. Tam eşleşme (title == query) - En yüksek öncelik
                        if (titleLower == queryLower)
                            return 10000;
                        
                        // 2. Başlıkta query ile başlayanlar
                        if (titleLower.StartsWith(queryLower))
                            return 5000;
                        
                        // 3. Başlıkta query tam olarak içerenler (kelime sınırlarında)
                        if (titleLower.Contains($" {queryLower} ") || titleLower.StartsWith($"{queryLower} ") || titleLower.EndsWith($" {queryLower}"))
                            return 3000;
                        
                        // 4. Başlıkta query içerenler
                        if (titleLower.Contains(queryLower))
                            return 2000;
                        
                        // 5. Kelime bazında tam eşleşme (tüm kelimeler başlıkta)
                        if (queryWords.Length > 1)
                        {
                            int fullWordMatches = queryWords.Count(qw => 
                                titleLower.Contains($" {qw} ") || 
                                titleLower.StartsWith($"{qw} ") || 
                                titleLower.EndsWith($" {qw}"));
                            
                            if (fullWordMatches == queryWords.Length)
                                return 1500 + (fullWordMatches * 100);
                        }
                        
                        // 6. Kelime bazında kısmi eşleşme
                        int wordMatches = 0;
                        foreach (var qw in queryWords)
                        {
                            if (titleLower.Contains(qw))
                                wordMatches++;
                        }
                        
                        if (wordMatches > 0)
                            return 500 + (wordMatches * 50);
                        
                        // 7. Synopsis'te query geçiyorsa (düşük öncelik)
                        if (synopsisLower.Contains(queryLower))
                            return 100;
                        
                        // 8. Synopsis'te kelime bazında eşleşme
                        int synopsisMatches = queryWords.Count(qw => synopsisLower.Contains(qw));
                        if (synopsisMatches > 0)
                            return synopsisMatches * 10;
                        
                        // Eşleşme yok
                        return 0;
                    })
                    .ThenByDescending(a => a.Score ?? 0) // Aynı relevance'da score'a göre
                    .ThenBy(a => a.Title) // Aynı score'da alfabetik
                    .ToList();
                }
                else
                {
                    // Query yoksa score'a göre sırala
                    results = results.OrderByDescending(a => a.Score ?? 0)
                        .ThenBy(a => a.Title)
                        .ToList();
                }

                // Pagination bilgisi
                int totalResults = 0;
                if (jsonDoc.RootElement.TryGetProperty("pagination", out var paginationProp))
                {
                    if (paginationProp.TryGetProperty("items", out var itemsProp) &&
                        itemsProp.TryGetProperty("total", out var totalProp))
                    {
                        totalResults = totalProp.GetInt32();
                    }
                }

                var searchResponse = new SearchAnimeResponse
                {
                    Results = results,
                    TotalResults = totalResults,
                    Page = request.Page,
                    TotalPages = (int)Math.Ceiling(totalResults / (double)request.Limit)
                };

                response.Response = searchResponse;
                return response.GenerateSuccess("Arama başarıyla tamamlandı (Jikan).");
            }
            catch (Exception ex)
            {
                return response.GenerateError(6002, $"Arama hatası: {ex.Message}");
            }
        }
    }
}

