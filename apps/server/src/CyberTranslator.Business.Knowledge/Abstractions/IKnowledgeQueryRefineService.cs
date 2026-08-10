namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeQueryRefineService
{
    Task<KnowledgeRefinedQuery> RefineAsync(
        string question,
        CancellationToken ct,
        IReadOnlyList<KnowledgeCategoryHint>? categories = null,
        IReadOnlyList<KnowledgeChatTurn>? history = null);
}
