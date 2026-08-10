namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeService
{
    Task<KnowledgeSpaceItem> CreateSpaceAsync(Guid userId, CreateKnowledgeSpaceRequest request, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeSpaceItem>> ListSpacesAsync(Guid userId, CancellationToken ct);
    Task<KnowledgeSpaceItem?> UpdateSpaceAsync(Guid userId, Guid spaceId, UpdateKnowledgeSpaceRequest request, CancellationToken ct);
    Task<bool> DeleteSpaceAsync(Guid userId, Guid spaceId, CancellationToken ct);

    Task<IReadOnlyList<KnowledgeCategoryItem>> ListCategoriesAsync(Guid userId, Guid spaceId, CancellationToken ct);
    Task<KnowledgeCategoryItem> CreateCategoryAsync(Guid userId, Guid spaceId, CreateKnowledgeCategoryRequest request, CancellationToken ct);
    Task<KnowledgeCategoryItem?> UpdateCategoryAsync(Guid userId, Guid spaceId, Guid categoryId, UpdateKnowledgeCategoryRequest request, CancellationToken ct);
    Task<bool> DeleteCategoryAsync(Guid userId, Guid spaceId, Guid categoryId, CancellationToken ct);
    Task<KnowledgeSourceItem> UpdateSourceCategoryAsync(Guid userId, Guid sourceId, UpdateKnowledgeSourceCategoryRequest request, CancellationToken ct);

    Task<KnowledgeSourceItem> UploadAsync(Guid userId, Guid spaceId, IFormFile file, Guid categoryId, CancellationToken ct);
    Task<KnowledgeSourceItem> IngestUrlAsync(Guid userId, KnowledgeUrlIngestRequest request, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeSourceItem>> ListSourcesAsync(Guid userId, Guid spaceId, string? category, string? tag, CancellationToken ct);
    Task<KnowledgeSourceItem?> GetSourceAsync(Guid userId, Guid sourceId, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeChunkItem>> ListChunksAsync(Guid userId, Guid sourceId, CancellationToken ct);
    Task<(Stream Stream, string ContentType, string FileName)?> OpenChunkAssetAsync(Guid userId, Guid chunkId, CancellationToken ct);
    Task<bool> DeleteSourceAsync(Guid userId, Guid sourceId, CancellationToken ct);
    Task<KnowledgeJobSummary> ReindexSourceAsync(Guid userId, Guid sourceId, CancellationToken ct);

    Task<IReadOnlyList<KnowledgeJobSummary>> ListJobsAsync(Guid userId, Guid? spaceId, CancellationToken ct);
    Task ProcessPendingJobsAsync(CancellationToken ct);
    Task ProcessPendingGraphExtractJobsAsync(CancellationToken ct);

    Task<KnowledgeAskResult> AskAsync(Guid userId, KnowledgeAskRequest request, CancellationToken ct);
    IAsyncEnumerable<string> AskStreamAsync(Guid userId, KnowledgeAskRequest request, CancellationToken ct);
    Task<KnowledgeAskResult> SearchAsync(Guid userId, KnowledgeSearchRequest request, CancellationToken ct);
    Task<(byte[] ZipBytes, string FileName)> ExportBriefAsync(Guid userId, KnowledgeExportBriefRequest request, CancellationToken ct);

    Task<IReadOnlyList<KnowledgeChatSessionItem>> ListChatSessionsAsync(Guid userId, Guid spaceId, CancellationToken ct);
    Task<KnowledgeChatSessionItem> CreateChatSessionAsync(Guid userId, CreateKnowledgeChatSessionRequest request, CancellationToken ct);
    Task<KnowledgeChatSessionItem?> UpdateChatSessionAsync(Guid userId, Guid sessionId, UpdateKnowledgeChatSessionRequest request, CancellationToken ct);
    Task<bool> DeleteChatSessionAsync(Guid userId, Guid sessionId, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeChatMessageItem>> ListChatMessagesAsync(Guid userId, Guid sessionId, CancellationToken ct);

    Task<KnowledgeCrawlSiteItem> CreateCrawlSiteAsync(Guid userId, CreateKnowledgeCrawlSiteRequest request, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeCrawlSiteItem>> ListCrawlSitesAsync(Guid userId, Guid spaceId, CancellationToken ct);
    Task<KnowledgeJobSummary> RunCrawlAsync(Guid userId, RunKnowledgeCrawlRequest request, CancellationToken ct);
    Task ProcessDueCrawlSitesAsync(CancellationToken ct);

    Task<KnowledgeExtractJobSummary> EnqueueGraphExtractAsync(Guid userId, Guid sourceId, CancellationToken ct);
    Task<KnowledgeOntologyItem> GetOntologyAsync(Guid userId, Guid spaceId, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeOntologyItem>> ListOntologyTemplatesAsync();
    Task<IReadOnlyList<KnowledgeEntityItem>> ListEntitiesAsync(Guid userId, Guid spaceId, string? q, string? type, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeNeighborItem>> ListNeighborsAsync(Guid userId, Guid entityId, CancellationToken ct);
    Task<KnowledgeGraphView> GetSpaceGraphAsync(Guid userId, Guid spaceId, string? q, string? type, int? limit, CancellationToken ct);
    Task<KnowledgeGraphStatusItem> GetGraphStatusAsync(CancellationToken ct);
    Task<KnowledgeGraphSyncResult> SyncSpaceGraphToNeo4jAsync(Guid userId, Guid spaceId, CancellationToken ct);

    Task<KnowledgeQdrantStatusItem> GetQdrantStatusAsync(CancellationToken ct);
    Task<KnowledgeQdrantSpaceSummary> GetQdrantSpaceSummaryAsync(Guid userId, Guid spaceId, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeQdrantPointItem>> ListQdrantPointsAsync(
        Guid userId, Guid spaceId, Guid? sourceId, int? limit, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeQdrantSearchHit>> DebugQdrantSearchAsync(
        Guid userId, Guid spaceId, KnowledgeQdrantSearchRequest request, CancellationToken ct);
}
