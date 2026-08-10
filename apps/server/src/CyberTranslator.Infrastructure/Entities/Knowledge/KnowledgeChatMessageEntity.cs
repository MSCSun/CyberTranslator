using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("KnowledgeChatMessage")]
public sealed class KnowledgeChatMessageEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid SessionId { get; set; }

    /// <summary>user / assistant</summary>
    [SugarColumn(Length = 20, IsNullable = false)]
    public string Role { get; set; } = "user";

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string Content { get; set; } = string.Empty;

    /// <summary>answer | search | brief</summary>
    [SugarColumn(Length = 20, IsNullable = true)]
    public string? Mode { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? CitationsJson { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? StepsJson { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Thinking { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? AnswerModel { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? GraphEntitiesJson { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
