using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Operations;
using KeremProject1backend.Services;
using Microsoft.AspNetCore.Mvc;

namespace KeremProject1backend.Controllers
{
    [Route("api/mal")]
    [ApiController]
    public class MalIntegrationController : ControllerBase
    {
        private readonly ApplicationContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _config;

        public MalIntegrationController(ApplicationContext context, IHttpClientFactory httpClientFactory, IConfiguration config)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _config = config;
        }

        [HttpGet("get-auth-url")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public IActionResult GetAuthUrl([FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz veya oturum süresi dolmuş."));

            var response = MalIntegrationOperations.GetAuthUrl(_config);
            return Ok(response);
        }

        [HttpPost("callback")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> HandleCallback([FromBody] MalCallbackRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await MalIntegrationOperations.HandleCallback(request, session, _context, _httpClientFactory, _config);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpGet("get-my-list")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> GetMyList([FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await MalIntegrationOperations.GetMyAnimeList(session, _context, _httpClientFactory, _config);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        /// <summary>
        /// Username ile direkt MAL listesini çeker (OAuth gerektirmez, load.json kullanır)
        /// Basit format: sadece id, title, image ve score
        /// </summary>
        [HttpPost("get-list-by-username")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> GetListByUsername([FromBody] GetAnimeListByUsernameRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new BaseResponse().GenerateError(1001, "Geçersiz istek."));

            var response = await MalIntegrationOperations.GetAnimeListByUsername(request.Username, _httpClientFactory, request.Status);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        /// <summary>
        /// Username ile detaylı MAL listesini çeker (OAuth gerektirmez, load.json kullanır)
        /// Detaylı format: tüm alanlar dahil (genres, demographics, dates, scores, vs.)
        /// </summary>
        [HttpPost("get-advanced-list-by-username")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> GetAdvancedListByUsername([FromBody] GetAnimeListByUsernameRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new BaseResponse().GenerateError(1001, "Geçersiz istek."));

            var response = await MalIntegrationOperations.GetAdvancedAnimeListByUsername(request.Username, _httpClientFactory, request.Status);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }
    }
}
