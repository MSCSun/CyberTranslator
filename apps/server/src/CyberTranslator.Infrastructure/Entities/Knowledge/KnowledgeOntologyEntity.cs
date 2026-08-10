using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("KnowledgeOntology")]
public sealed class KnowledgeOntologyEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid SpaceId { get; set; }

    public Guid UserId { get; set; }

    /// <summary>dam_safety | water_dispatch | custom</summary>
    [SugarColumn(Length = 80)]
    public string Code { get; set; } = "dam_safety";

    [SugarColumn(Length = 200)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)")]
    public string EntityTypesJson { get; set; } = "[]";

    [SugarColumn(ColumnDataType = "nvarchar(max)")]
    public string RelationTypesJson { get; set; } = "[]";

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? FieldHintsJson { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}
