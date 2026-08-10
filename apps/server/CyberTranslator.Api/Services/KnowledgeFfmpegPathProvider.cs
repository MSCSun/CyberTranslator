using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services;

public sealed class KnowledgeFfmpegPathProvider : IFfmpegPathProvider
{
    private readonly KnowledgeOptions _knowledge;
    private readonly DramaOptions _drama;

    public KnowledgeFfmpegPathProvider(IOptions<KnowledgeOptions> knowledge, IOptions<DramaOptions> drama)
    {
        _knowledge = knowledge.Value;
        _drama = drama.Value;
    }

    public string? FfmpegPath =>
        !string.IsNullOrWhiteSpace(_knowledge.FfmpegPath) ? _knowledge.FfmpegPath : _drama.FfmpegPath;
}
