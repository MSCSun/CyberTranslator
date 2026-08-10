namespace CyberTranslator.Business.Auth.Options;

public sealed class FaceAuthOptions
{
    public const string SectionName = "FaceAuth";

    /// <summary>人脸检测最低置信度。</summary>
    public float MinDetectionScore { get; set; } = 0.7f;

    /// <summary>是否允许游客账号绑定人脸。</summary>
    public bool AllowGuestBind { get; set; }
}
