namespace CyberTranslator.Business.Knowledge.Options;

public sealed class KnowledgeMultimodalEmbedOptions
{
    public bool Enabled { get; set; } = false;

    /// <summary>Ollama | OpenAICompatible</summary>
    public string Provider { get; set; } = "Ollama";

    public string BaseUrl { get; set; } = "http://localhost:11434";

    public string? ApiKey { get; set; }

    public string Model { get; set; } = "nomic-embed-text";

    public int VectorSize { get; set; } = 768;

    public int TimeoutSeconds { get; set; } = 120;
}
