using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Services;
using CyberTranslator.Business.Knowledge.Services.Graph;
using CyberTranslator.Business.Knowledge.Services.Parsers;
using CyberTranslator.Business.Knowledge.Services.Workers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.DependencyInjection;

public static class KnowledgeServiceCollectionExtensions
{
    public static IServiceCollection AddKnowledgeBusiness(this IServiceCollection services)
    {
        services.AddSingleton<IDocumentParser, TextDocumentParser>();
        services.AddSingleton<IDocumentParser, PdfDocumentParser>();
        services.AddSingleton<IDocumentParser, DocxDocumentParser>();
        services.AddSingleton<IDocumentParser, XlsxDocumentParser>();
        services.AddSingleton<IDocumentParser, PptxDocumentParser>();
        services.AddSingleton<IDocumentParser, HtmlDocumentParser>();
        services.AddSingleton<IDocumentParser, LegacyOfficeDocumentParser>();
        services.AddSingleton<MediaDocumentParser>();
        services.AddSingleton<IDocumentParser>(sp => sp.GetRequiredService<MediaDocumentParser>());
        services.AddSingleton<IDocumentParser, ImageDocumentParser>();
        services.AddSingleton<DocumentParserRegistry>();

        services.AddScoped<LayoutOcrClient>();
        services.AddScoped<OllamaLayoutOcrClient>();
        services.AddScoped<ILayoutOcrClient, CompositeLayoutOcrClient>();
        services.AddScoped<IMultimodalEmbedClient, MultimodalEmbedClient>();
        services.AddScoped<IDocumentImageExtractor, DocumentImageExtractor>();
        services.AddScoped<IKnowledgeImageCaptionService, KnowledgeImageCaptionService>();
        services.AddScoped<IKnowledgeModalityRouter, KnowledgeModalityRouter>();
        services.AddScoped<IKnowledgeExtractService, KnowledgeExtractService>();
        services.AddScoped<IKnowledgeQueryRefineService, KnowledgeQueryRefineService>();
        services.AddScoped<IKnowledgeGraphExtractService, KnowledgeGraphExtractService>();
        services.AddScoped<IKnowledgeGraphStore, Neo4jKnowledgeGraphStore>();
        services.AddScoped<IKnowledgeVectorStore, KnowledgeVectorStore>();
        services.AddScoped<IKnowledgeUrlFetcher, KnowledgeUrlFetcher>();
        services.AddScoped<IKnowledgeService, KnowledgeService>();

        services.AddHttpClient(nameof(KnowledgeUrlFetcher), (sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<KnowledgeOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(Math.Max(5, opts.UrlFetchTimeoutSeconds));
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CyberTranslator-KnowledgeBot/1.0");
        });
        services.AddHttpClient(nameof(LayoutOcrClient));
        services.AddHttpClient(nameof(MultimodalEmbedClient));
        services.AddHttpClient(nameof(Neo4jKnowledgeGraphStore));

        services.AddHostedService<KnowledgeIngestWorker>();
        return services;
    }
}
