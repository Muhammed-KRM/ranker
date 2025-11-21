using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Operations;
using Microsoft.AspNetCore.Mvc;

namespace KeremProject1backend.Controllers
{
    [Route("api/search")]
    [ApiController]
    public class SearchController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _config;

        public SearchController(IHttpClientFactory httpClientFactory, IConfiguration config)
        {
            _httpClientFactory = httpClientFactory;
            _config = config;
        }

        [HttpPost("anime")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> SearchAnime([FromBody] SearchAnimeRequest request)
        {
            var response = await SearchOperations.SearchAnime(request, _httpClientFactory, _config);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpGet("anime")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> SearchAnimeGet([FromQuery] string? query, [FromQuery] string? genre, [FromQuery] int? year, [FromQuery] double? minScore, [FromQuery] double? maxScore, [FromQuery] int page = 1, [FromQuery] int limit = 25)
        {
            var request = new SearchAnimeRequest
            {
                Query = query,
                Genre = genre,
                Year = year,
                MinScore = minScore,
                MaxScore = maxScore,
                Page = page,
                Limit = limit
            };

            var response = await SearchOperations.SearchAnime(request, _httpClientFactory, _config);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }
    }
}

