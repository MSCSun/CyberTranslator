using CyberTranslator.Core.Llm;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Route("api/models")]
public sealed class ModelsController : ControllerBase
{
    private readonly IOllamaClient _ollama;

    public ModelsController(IOllamaClient ollama)
    {
        _ollama = ollama;
    }

    [HttpGet("ollama")]
    public async Task<IActionResult> GetOllamaModels(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _ollama.GetModelsAsync(cancellationToken));
        }
        catch
        {
            return Ok(new[] { "qwen2:7b", "llama3", "nomic-embed-text" });
        }
    }
}
