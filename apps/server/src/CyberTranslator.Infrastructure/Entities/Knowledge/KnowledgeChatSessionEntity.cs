using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("KnowledgeChatSession")]
public sealed class KnowledgeChatSessionEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SpaceId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Title { get; set; } = "新会话";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}
