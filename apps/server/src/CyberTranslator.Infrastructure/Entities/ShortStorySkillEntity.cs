using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("ShortStorySkill")]
public sealed class ShortStorySkillEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string Content { get; set; } = string.Empty;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Tags { get; set; }

    [SugarColumn(DefaultValue = "0")]
    public bool IsSystemDefault { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

