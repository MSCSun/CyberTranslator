namespace CyberTranslator.Core.Llm;

public sealed record ResolvedModel(
    ILLMClient Client,
    string ModelName,
    string ProviderName,
    bool IsRemote,
    string Purpose);
