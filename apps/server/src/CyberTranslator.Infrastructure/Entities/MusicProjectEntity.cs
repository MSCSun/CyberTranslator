using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>音乐项目。Status: 0=Draft 1=Active 2=Archived</summary>
[SugarTable("MusicProject")]
public sealed class MusicProjectEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? Genre { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? MoodTags { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Description { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? LinkedNovelId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? SkillId { get; set; }

    public int Status { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

