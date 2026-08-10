namespace CyberTranslator.Core.Llm;

public interface IModelRouter
{
    Task<ILLMClient> ResolveAsync(Guid userId, string purpose, CancellationToken ct);
    Task<ResolvedModel> ResolveWithInfoAsync(Guid userId, string purpose, CancellationToken ct);
}
