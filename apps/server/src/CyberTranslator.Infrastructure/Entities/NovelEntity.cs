using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("Novel")]
public sealed class NovelEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(Length = 50, IsNullable = true)]
    public string? Genre { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? UserDescription { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ReferenceFileName { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? ReferenceFileHash { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? OutlineFilePath { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? SkillFilePath { get; set; }

    /// <summary>
    /// 0=创作项目 1=参考库项目
    /// </summary>
    [SugarColumn(DefaultValue = "0")]
    public int ProjectType { get; set; }

    /// <summary>
    /// 0=长篇 1=短篇
    /// </summary>
    [SugarColumn(DefaultValue = "0")]
    public int FictionFormat { get; set; }

    /// <summary>
    /// 0=未设 1=男频 2=女频 3=通用
    /// </summary>
    [SugarColumn(DefaultValue = "0")]
    public int AudienceGender { get; set; }

    /// <summary>
    /// 逗号分隔的内容标签，如「悬疑,都市」
    /// </summary>
    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ContentTags { get; set; }

    /// <summary>
    /// 短篇目标字数（按目标篇幅生成，同时作为硬上限），默认 10000
    /// </summary>
    [SugarColumn(DefaultValue = "10000")]
    public int MaxWordCount { get; set; } = 10000;

    /// <summary>
    /// 创作项目关联的参考库 ID
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public Guid? SourceReferenceId { get; set; }

    /// <summary>
    /// 详情创建时的风格描述
    /// </summary>
    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? StylePreset { get; set; }

    /// <summary>
    /// 参考库专用：0=待解析 1=切割中 2=分析中 3=已完成 -1=失败
    /// </summary>
    [SugarColumn(DefaultValue = "0")]
    public int ParseStatus { get; set; }

    /// <summary>
    /// 0=初始 1=已解析 2=已生成角色 3=已生成目录 4=已完成
    /// </summary>
    public int Status { get; set; }

    /// <summary>
    /// 0=连载中 1=已完结
    /// </summary>
    [SugarColumn(DefaultValue = "0")]
    public int SerialStatus { get; set; }

    /// <summary>
    /// 手动发布标记：0=未标记已发布 1=已标记已发布（用于防止重复使用）
    /// </summary>
    [SugarColumn(DefaultValue = "0")]
    public int PublishMark { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? CoverImageUrl { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? PublishedAt { get; set; }
}

