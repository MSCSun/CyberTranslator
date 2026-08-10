using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("KnowledgeRelation")]
public sealed class KnowledgeRelationEdge
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SpaceId { get; set; }

    public Guid SourceId { get; set; }

    [SugarColumn(Length = 100)]
    public string Type { get; set; } = string.Empty;

    public Guid FromEntityId { get; set; }

    public Guid ToEntityId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? EvidenceChunkId { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? GraphEdgeId { get; set; }

    public DateTime CreatedAt { get; set; }
}
