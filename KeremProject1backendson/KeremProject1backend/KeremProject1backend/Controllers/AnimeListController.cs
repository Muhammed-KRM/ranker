using KeremProject1backend.Models.DBs;
using KeremProject1backend.Models.Requests;
using KeremProject1backend.Models.Responses;
using KeremProject1backend.Operations;
using KeremProject1backend.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace KeremProject1backend.Controllers
{
    [Route("api/list")]
    [ApiController]
    public class AnimeListController : ControllerBase
    {
        private readonly ApplicationContext _context;
        private readonly IConfiguration _configuration;

        public AnimeListController(ApplicationContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        [HttpPost("create")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> CreateList([FromBody] CreateListRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.CreateList(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPut("save")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> SaveList([FromBody] SaveListRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.SaveList(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpGet("{listId}")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> GetList(int listId, [FromHeader(Name = "Token")] string? token = null, [FromServices] IHttpClientFactory httpClientFactory = null!, [FromServices] IConfiguration config = null!)
        {
            ClaimsPrincipal? session = null;
            if (!string.IsNullOrEmpty(token))
            {
                session = SessionService.TestToken(token);
            }

            var response = await AnimeListOperations.GetList(listId, session, _context, httpClientFactory, config);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpGet("all")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> GetAllLists([FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.GetAllLists(session, _context, _configuration);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        /// <summary>
        /// Bir kullanıcının tüm public listelerini getirir (profil sayfası için)
        /// </summary>
        [HttpGet("user/{userId}")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> GetUserPublicLists(int userId, [FromHeader(Name = "Token")] string? token = null)
        {
            ClaimsPrincipal? session = null;
            if (!string.IsNullOrEmpty(token))
            {
                session = SessionService.TestToken(token);
            }

            var response = await AnimeListOperations.GetUserPublicLists(userId, session, _context, _configuration);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("convert-to-fusion")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> ConvertToFusion([FromBody] ConvertToFusionRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.ConvertToFusion(request.ListId, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("convert-to-ranked")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> ConvertToRanked([FromBody] ConvertToRankedRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.ConvertToRanked(request.ListId, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpDelete("{listId}")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> DeleteList(int listId, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.DeleteList(listId, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPatch("{listId}/title")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> UpdateListTitle(int listId, [FromBody] UpdateListTitleRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            if (listId != request.ListId)
                return BadRequest(new BaseResponse().GenerateError(3014, "Liste ID'leri eşleşmiyor."));

            var response = await AnimeListOperations.UpdateListTitle(listId, request.Title, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("item/add")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> AddItem([FromBody] AddItemRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.AddItem(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpDelete("item/remove")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> RemoveItem([FromBody] RemoveItemRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.RemoveItem(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("tier/add")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> AddTier([FromBody] AddTierRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.AddTier(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPut("tier/update")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> UpdateTier([FromBody] UpdateTierRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.UpdateTier(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpDelete("tier/remove")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> RemoveTier([FromBody] RemoveTierRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.RemoveTier(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("check-duplicate")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> CheckDuplicate([FromBody] CheckDuplicateRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.CheckDuplicate(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpGet("{listId}/statistics")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> GetListStatistics(int listId, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.GetListStatistics(listId, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("swap-ranks")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> SwapRanks([FromBody] SwapRanksRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.SwapRanks(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("reset-ranks")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> ResetRanks([FromBody] ResetRanksRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.ResetRanks(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("bulk-add-items")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> BulkAddItems([FromBody] BulkAddItemsRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.BulkAddItems(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("bulk-remove-items")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        public async Task<IActionResult> BulkRemoveItems([FromBody] BulkRemoveItemsRequest request, [FromHeader] string token)
        {
            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.BulkRemoveItems(request, session, _context);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }

        /// <summary>
        /// Liste görseli yükleme
        /// </summary>
        [HttpPost("{listId}/upload-image")]
        [Consumes("multipart/form-data")]
        [Produces("application/json", Type = typeof(BaseResponse))]
        [ApiExplorerSettings(IgnoreApi = true)] // Swagger'dan gizle - IFormFile Swagger'da 500 hatası veriyor
        public async Task<IActionResult> UploadListImage(int listId, [FromHeader(Name = "Token")] string? token = null, [FromForm] IFormFile? file = null)
        {
            if (string.IsNullOrEmpty(token))
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token gerekli."));

            var session = SessionService.TestToken(token);
            if (session == null)
                return Unauthorized(new BaseResponse().GenerateError(1000, "Token geçersiz."));

            var response = await AnimeListOperations.UploadListImage(listId, session, file, _context, _configuration);
            if (response.Errored) return BadRequest(response);
            return Ok(response);
        }
    }
}
