using CyberTranslator.Core.Models;
using CyberTranslator.Infrastructure.Abstractions;
using System.Security.Claims;
using CyberTranslator.Infrastructure.Persistence;
using CyberTranslator.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/phrases")]
public sealed class PhrasesController : ControllerBase
{
    private readonly ICommonPhraseStore _phrases;

    public PhrasesController(ICommonPhraseStore phrases)
    {
        _phrases = phrases;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<CommonPhrase>>> List([FromQuery] CommonPhraseQuery query)
    {
        return Ok(await _phrases.SearchAsync(GetUserId(), query));
    }

    [HttpPost]
    public async Task<ActionResult<CommonPhrase>> Create(CommonPhraseRequest request)
    {
        return Ok(await _phrases.CreateAsync(GetUserId(), request));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CommonPhrase>> Update(Guid id, CommonPhraseRequest request)
    {
        var phrase = await _phrases.UpdateAsync(GetUserId(), id, request);
        return phrase is null ? NotFound() : Ok(phrase);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        return await _phrases.DeleteAsync(GetUserId(), id) ? NoContent() : NotFound();
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
