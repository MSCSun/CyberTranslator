using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("NovelCharacterRelation")]
public sealed class NovelCharacterRelationEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid NovelId { get; set; }

    public Guid CharacterAId { get; set; }

    public Guid CharacterBId { get; set; }

    [SugarColumn(Length = 50, IsNullable = true)]
    public string? RelationType { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Description { get; set; }

    /// <summary>
    /// 关系强度 0~1
    /// </summary>
    public double Strength { get; set; }

    public DateTime CreatedAt { get; set; }
}

