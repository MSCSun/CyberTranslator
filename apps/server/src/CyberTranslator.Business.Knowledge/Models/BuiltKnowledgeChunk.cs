namespace CyberTranslator.Business.Knowledge.Models;

public sealed class BuiltKnowledgeChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ParentChunkId { get; set; }
    public int ChunkIndex { get; set; }
    public string ChunkRole { get; set; } = "child";
    public string Content { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string? Anchor { get; set; }
    public string Modality { get; set; } = "text";
    public string Lane { get; set; } = "textified";
    public string? HeadingPath { get; set; }
    public int? Page { get; set; }
    public int? Slide { get; set; }
    public int? StartMs { get; set; }
    public int? EndMs { get; set; }
    public string? AssetPath { get; set; }
    public string? BBoxJson { get; set; }
    public string? ProvenanceLabel { get; set; }
}
