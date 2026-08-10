namespace CyberTranslator.Api.Options;

public sealed class WeChatMpOptions
{
    public const string SectionName = "WeChatMp";
    public string ApiBaseUrl { get; set; } = "https://api.weixin.qq.com";
}
