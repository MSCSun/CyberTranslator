using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("UserFace")]
public sealed class UserFaceEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    [SugarColumn(IsNullable = false)]
    public Guid UserId { get; set; }

    /// <summary>人脸特征向量（float 按小端序序列化为字节）。</summary>
    [SugarColumn(ColumnDataType = "varbinary(max)", IsNullable = false)]
    public byte[] Embedding { get; set; } = Array.Empty<byte>();

    public int FeatureSize { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}
