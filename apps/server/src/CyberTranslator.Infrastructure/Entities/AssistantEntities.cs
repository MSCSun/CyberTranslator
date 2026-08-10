using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("AssistantSession")]
public sealed class AssistantSessionEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Title { get; set; } = "新会话";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

[SugarTable("AssistantMessage")]
public sealed class AssistantMessageEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid SessionId { get; set; }

    /// <summary>user / assistant</summary>
    [SugarColumn(Length = 20, IsNullable = false)]
    public string Role { get; set; } = "user";

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

