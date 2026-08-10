namespace CyberTranslator.Api.Options;

public sealed class QimaoOptions
{
    public const string SectionName = "Qimao";

    public string BaseUrl { get; set; } = "https://zuozhe.qimao.com";

    /// <summary>CSRF 请求头名称，如 X-Csrf-Token、X-Secsdk-Csrf-Token。</summary>
    public string CsrfHeaderName { get; set; } = "X-Csrf-Token";

    public string? EncryptionKey { get; set; }
    public int CredentialTtlDays { get; set; } = 45;
    public int MaxRetryCount { get; set; } = 3;

    public string AccountInfoPath { get; set; } = "/front/api/author/info";
    public string BookListPath { get; set; } = "/front/api/author/book/list";
    public string CategoryListPath { get; set; } = "/front/api/author/book/category_list";
    public string CreateBookPath { get; set; } = "/front/api/author/book/create";
    public string VolumeListPath { get; set; } = "/front/api/author/volume/list";
    public string ChapterListPath { get; set; } = "/front/api/author/chapter/list";
    public string NewDraftPath { get; set; } = "/front/api/author/chapter/new";
    public string SaveDraftPath { get; set; } = "/front/api/author/chapter/save_draft";

    public string ShortStoryListPath { get; set; } = "/front/api/author/short_story/list";
    public string ShortStoryCreatePath { get; set; } = "/front/api/author/short_story/create";
    public string ShortStorySavePath { get; set; } = "/front/api/author/short_story/save_draft";

    /// <summary>dedicated=短篇专用 save 接口；article=复用长篇 new+save 章节 API。</summary>
    public string ShortStoryPublishMode { get; set; } = "dedicated";

    public string ShortStoryEditorUrlPattern { get; set; } = "/front/page/editor/{storyId}";
}
