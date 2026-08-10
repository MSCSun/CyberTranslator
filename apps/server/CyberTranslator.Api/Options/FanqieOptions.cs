namespace CyberTranslator.Api.Options;

public sealed class FanqieOptions
{
    public const string SectionName = "Fanqie";

    /// <summary>加密 Cookie/CSRF 的密钥；留空则回退到 Jwt:SigningKey。</summary>
    public string? EncryptionKey { get; set; }

    /// <summary>凭证默认有效天数（用于过期提醒）。</summary>
    public int CredentialTtlDays { get; set; } = 45;

    /// <summary>发布任务最大重试次数。</summary>
    public int MaxRetryCount { get; set; } = 3;

    /// <summary>单日建议上传字数上限（提示用）。</summary>
    public int DailyWordLimitHint { get; set; } = 50000;

    /// <summary>短故事列表 API（可通过 appsettings 覆盖，便于抓包后更新）。</summary>
    public string ShortStoryListPath { get; set; } = "/api/author/short_story/list/v0";

    /// <summary>短故事创建 API（POST，返回 data.item_id）。</summary>
    public string ShortStoryCreatePath { get; set; } = "/api/author/short_article/new/v0/";

    /// <summary>短故事保存正文 API（dedicated 模式为 short_article/cover/v0）。</summary>
    public string ShortStorySavePath { get; set; } = "/api/author/short_article/cover/v0/";

    /// <summary>短故事发布 API（article 模式下为 publish_article）。</summary>
    public string ShortStoryPublishPath { get; set; } = "/api/author/publish_article/v0/";

    /// <summary>
    /// 短故事发布模式：dedicated=short_article/cover 存草稿（publish-short 编辑页抓包确认）；
    /// article=复用连载章节 API（new_article + cover_article + publish_article）。
    /// </summary>
    public string ShortStoryPublishMode { get; set; } = "dedicated";

    /// <summary>短故事编辑器页面 URL 模式（用于文档与绑定说明）。</summary>
    public string ShortStoryEditorUrlPattern { get; set; } = "/main/writer/publish-short/{storyId}";
}
