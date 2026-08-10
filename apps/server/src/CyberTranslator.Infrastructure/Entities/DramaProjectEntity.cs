using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>漫剧项目。Status: 0=Draft 1=Active 2=Archived</summary>
[SugarTable("DramaProject")]
public sealed class DramaProjectEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(IsNullable = false)]
    public Guid NovelId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? ChapterFromId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? ChapterToId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? SkillId { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Description { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? ContextSummary { get; set; }

    public int Status { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

