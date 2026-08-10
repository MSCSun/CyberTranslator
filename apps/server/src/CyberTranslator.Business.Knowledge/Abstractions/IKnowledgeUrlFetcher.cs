namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeUrlFetcher
{
    Task<FetchedPage> FetchAsync(string url, CancellationToken ct);
    Task<IReadOnlyList<FetchedPage>> CrawlAsync(string seedUrl, string allowedHost, int maxDepth, int maxPages, CancellationToken ct);
}
