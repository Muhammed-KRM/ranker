using KeremProject1backend.Models.Responses;
using System.Net.Http.Json;

namespace KeremProject1backend.Services
{
    public static class JikanService
    {
        private const string JikanApiBaseUrl = "https://api.jikan.moe/v4";

        public static async Task<JikanData?> GetAnimeDetails(int malId, IHttpClientFactory httpClientFactory)
        {
            try
            {
                var client = httpClientFactory.CreateClient("Jikan");
                var response = await client.GetFromJsonAsync<JikanAnimeResponse>($"{JikanApiBaseUrl}/anime/{malId}");

                // Rate limit'e takılmamak için kısa bir bekleme
                await Task.Delay(500);

                return response?.Data;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Jikan API'den tüm genre'ları getir
        /// </summary>
        public static async Task<List<string>> GetGenres(IHttpClientFactory httpClientFactory)
        {
            try
            {
                var client = httpClientFactory.CreateClient("Jikan");
                var response = await client.GetStringAsync($"{JikanApiBaseUrl}/genres/anime");

                var jsonDoc = System.Text.Json.JsonDocument.Parse(response);
                var genres = new List<string>();

                if (jsonDoc.RootElement.TryGetProperty("data", out var data))
                {
                    foreach (var item in data.EnumerateArray())
                    {
                        if (item.TryGetProperty("name", out var nameProp))
                        {
                            var name = nameProp.GetString();
                            if (!string.IsNullOrEmpty(name))
                                genres.Add(name);
                        }
                    }
                }

                return genres.OrderBy(g => g).ToList();
            }
            catch (Exception)
            {
                // Hata durumunda yaygın genre'ları döndür
                return new List<string>
                {
                    "Action", "Adventure", "Comedy", "Drama", "Ecchi", "Fantasy",
                    "Horror", "Mahou Shoujo", "Mecha", "Music", "Mystery", "Psychological",
                    "Romance", "Sci-Fi", "Slice of Life", "Sports", "Supernatural", "Thriller"
                };
            }
        }
    }
}
