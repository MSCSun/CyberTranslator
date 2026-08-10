using CyberTranslator.Core.Models;
using System.Security.Claims;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/translation")]
public sealed class TranslationController : ControllerBase
{
    private readonly ITranslationService _translationService;

    public TranslationController(ITranslationService translationService)
    {
        _translationService = translationService;
    }

    [HttpGet("history")]
    public async Task<ActionResult<PagedResult<TranslationRecord>>> History([FromQuery] TranslationHistoryQuery query)
    {
        return Ok(await _translationService.GetHistoryAsync(GetUserId(), query));
    }

    [HttpGet("favorites")]
    public async Task<ActionResult<PagedResult<TranslationRecord>>> Favorites([FromQuery] TranslationHistoryQuery query)
    {
        return Ok(await _translationService.GetFavoritesAsync(GetUserId(), query));
    }

    [HttpPost("{id:guid}/favorite")]
    public async Task<IActionResult> Favorite(Guid id)
    {
        return await _translationService.SetFavoriteAsync(GetUserId(), id, true) ? Ok(new { id, isFavorite = true }) : NotFound();
    }

    [HttpDelete("{id:guid}/favorite")]
    public async Task<IActionResult> Unfavorite(Guid id)
    {
        return await _translationService.SetFavoriteAsync(GetUserId(), id, false) ? Ok(new { id, isFavorite = false }) : NotFound();
    }

    [HttpPost("feedback")]
    public IActionResult Feedback(TranslationFeedbackRequest request)
    {
        return Ok(new { accepted = true, request.TranslationRecordId });
    }

    [HttpPost("similar")]
    public async Task<ActionResult<IReadOnlyList<SimilarTranslationResult>>> Similar(SimilarTranslationRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _translationService.SearchSimilarAsync(GetUserId(), request, cancellationToken));
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
