using CyberTranslator.Core.Models;
using System.Security.Claims;
using CyberTranslator.Api.Hubs;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/novel")]
public sealed class NovelController : ControllerBase
{
    private readonly INovelService _novelService;
    private readonly IWebHostEnvironment _environment;

    public NovelController(INovelService novelService, IWebHostEnvironment environment)
    {
        _novelService = novelService;
        _environment = environment;
    }

    // ─── 项目管理 ─────────────────────────────────────────

    /// <summary>创建小说项目（可附带上传参考 TXT 文件）</summary>
    [HttpPost]
    [RequestSizeLimit(100 * 1024 * 1024)] // 100MB
    public async Task<ActionResult<NovelDetail>> Create(
        [FromForm] string title,
        [FromForm] string? userDescription,
        [FromForm] string? genre,
        IFormFile? referenceFile,
        [FromForm] int audienceGender = 3,
        CancellationToken ct = default)
    {
        var request = new CreateNovelRequest(title, userDescription, genre, audienceGender);
        Stream? fileStream = referenceFile?.OpenReadStream();
        var result = await _novelService.CreateProjectAsync(
            GetUserId(), request, fileStream, referenceFile?.FileName, ct);
        return Ok(result);
    }

    /// <summary>列出我的小说项目</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<NovelSummary>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] int? fictionFormat = null)
    {
        var items = await _novelService.ListProjectsAsync(GetUserId(), page, pageSize, fictionFormat);
        return Ok(new PagedResult<NovelSummary>(items, items.Count, page, pageSize));
    }

    /// <summary>获取小说详情</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<NovelDetail>> Get(Guid id)
    {
        var novel = await _novelService.GetProjectAsync(GetUserId(), id);
        return novel is null ? NotFound() : Ok(novel);
    }

    /// <summary>获取书本资料（管理页详情）</summary>
    [HttpGet("{id:guid}/book-profile")]
    public async Task<ActionResult<NovelBookProfile>> GetBookProfile(Guid id, CancellationToken ct)
    {
        var profile = await _novelService.GetBookProfileAsync(GetUserId(), id, ct);
        return profile is null ? NotFound() : Ok(profile);
    }

    /// <summary>更新书本元数据（连载状态等）</summary>
    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<NovelDetail>> UpdateBook(Guid id, UpdateNovelBookRequest request, CancellationToken ct)
    {
        try
        {
            var novel = await _novelService.UpdateBookAsync(GetUserId(), id, request, ct);
            return novel is null ? NotFound() : Ok(novel);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>删除小说项目</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        return await _novelService.DeleteProjectAsync(GetUserId(), id) ? NoContent() : NotFound();
    }

  // ─── 详情创建 & 二创 ───────────────────────────────────

    /// <summary>详情创建：概要 + 风格 + 书名</summary>
    [HttpPost("create-from-brief")]
    public async Task<ActionResult<NovelDetail>> CreateFromBrief(CreateFromBriefRequest request, CancellationToken ct)
    {
        return Ok(await _novelService.CreateFromBriefAsync(GetUserId(), request, ct));
    }

    /// <summary>创建短篇小说项目（标题 + 概要 + 标签 + SKILL）</summary>
    [HttpPost("short-story/create")]
    public async Task<ActionResult<ShortStoryCreateResult>> CreateShortStory(
        CreateShortStoryRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.CreateShortStoryAsync(GetUserId(), request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>基于参考库二创创建小说项目</summary>
    [HttpPost("create-from-reference")]
    public async Task<ActionResult<CreativeFrameworkResult>> CreateFromReference(
        CreateFromReferenceRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.CreateFromReferenceAsync(GetUserId(), request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ─── 参考库 ───────────────────────────────────────────

    /// <summary>上传 TXT 创建参考库项目</summary>
    [HttpPost("reference")]
    [RequestSizeLimit(100 * 1024 * 1024)]
    public async Task<ActionResult<ReferenceDetail>> CreateReference(
        [FromForm] string title,
        IFormFile referenceFile,
        CancellationToken ct)
    {
        if (referenceFile is null) return BadRequest(new { message = "请上传 TXT 文件。" });
        try
        {
            await using var stream = referenceFile.OpenReadStream();
            var result = await _novelService.CreateReferenceAsync(
                GetUserId(), title, stream, referenceFile.FileName, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>列出参考库项目</summary>
    [HttpGet("reference")]
    public async Task<ActionResult<IReadOnlyList<ReferenceSummary>>> ListReferences(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        return Ok(await _novelService.ListReferencesAsync(GetUserId(), page, pageSize));
    }

    /// <summary>获取参考库详情</summary>
    [HttpGet("reference/{id:guid}")]
    public async Task<ActionResult<ReferenceDetail>> GetReference(Guid id)
    {
        var detail = await _novelService.GetReferenceAsync(GetUserId(), id);
        return detail is null ? NotFound() : Ok(detail);
    }

    /// <summary>触发参考库解析流水线</summary>
    [HttpPost("reference/{id:guid}/parse")]
    public async Task<IActionResult> ParseReference(Guid id, CancellationToken ct)
    {
        try
        {
            await _novelService.ParseReferenceLibraryAsync(GetUserId(), id, ct);
            return Ok(new { message = "解析完成" });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>参考库章节列表</summary>
    [HttpGet("reference/{id:guid}/chapters")]
    public async Task<ActionResult<IReadOnlyList<ReferenceChapterItem>>> GetReferenceChapters(Guid id)
    {
        try
        {
            return Ok(await _novelService.GetReferenceChaptersAsync(GetUserId(), id));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>参考库人物列表</summary>
    [HttpGet("reference/{id:guid}/characters")]
    public async Task<ActionResult<IReadOnlyList<ReferenceCharacterItem>>> GetReferenceCharacters(Guid id)
    {
        try
        {
            return Ok(await _novelService.GetReferenceCharactersAsync(GetUserId(), id));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ─── 解析 ─────────────────────────────────────────────

    /// <summary>解析参考小说，生成大纲 + SKILL.md</summary>
    [HttpPost("{id:guid}/parse")]
    public async Task<ActionResult<ParseResult>> Parse(Guid id, CancellationToken ct)
    {
        try
        {
            var result = await _novelService.ParseReferenceAsync(GetUserId(), id, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>结合范本解析和用户创意生成新书创作框架</summary>
    [HttpPost("{id:guid}/framework")]
    public async Task<ActionResult<CreativeFrameworkResult>> GenerateFramework(
        Guid id, CreativeFrameworkRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.GenerateCreativeFrameworkAsync(GetUserId(), id, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ─── 角色 ─────────────────────────────────────────────

    /// <summary>生成角色列表 + 关系</summary>
    [HttpPost("{id:guid}/characters")]
    public async Task<ActionResult<IReadOnlyList<NovelCharacterItem>>> GenerateCharacters(Guid id, CancellationToken ct)
    {
        try
        {
            var result = await _novelService.GenerateCharactersAsync(GetUserId(), id, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>获取角色列表</summary>
    [HttpGet("{id:guid}/characters")]
    public async Task<ActionResult<IReadOnlyList<NovelCharacterItem>>> GetCharacters(Guid id)
    {
        try
        {
            return Ok(await _novelService.GetCharactersAsync(GetUserId(), id));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>批量保存角色修改（新增/更新/删除）</summary>
    [HttpPut("{id:guid}/characters")]
    public async Task<ActionResult<IReadOnlyList<NovelCharacterItem>>> SaveCharacters(
        Guid id, SaveCharactersRequest request)
    {
        try
        {
            return Ok(await _novelService.SaveCharactersAsync(GetUserId(), id, request));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>获取角色关系图数据（3D 可视化用）</summary>
    [HttpGet("{id:guid}/characters/graph")]
    public async Task<ActionResult<CharacterGraphData>> GetCharacterGraph(Guid id)
    {
        var graph = await _novelService.GetCharacterGraphAsync(GetUserId(), id);
        return Ok(graph);
    }

    /// <summary>从单章正文反向同步人物到人物库</summary>
    [HttpPost("{id:guid}/characters/sync-from-chapter/{chapterId:guid}")]
    public async Task<ActionResult<SyncCharactersFromChapterResult>> SyncCharactersFromChapter(
        Guid id, Guid chapterId, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.SyncCharactersFromChapterAsync(GetUserId(), id, chapterId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>根据已生成正文校准人物库（剔除未出场、补充新人物）</summary>
    [HttpPost("{id:guid}/characters/reconcile-from-content")]
    public async Task<ActionResult<ReconcileCharactersFromContentResult>> ReconcileCharactersFromContent(
        Guid id, ReconcileCharactersFromContentRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.ReconcileCharactersFromContentAsync(GetUserId(), id, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ─── 章节 ─────────────────────────────────────────────

    /// <summary>生成目录 + 每集描述</summary>
    [HttpPost("{id:guid}/chapters")]
    public async Task<ActionResult<IReadOnlyList<NovelChapterItem>>> GenerateChapters(
        Guid id, GenerateChaptersRequest request, CancellationToken ct)
    {
        try
        {
            var result = await _novelService.GenerateChaptersAsync(
                GetUserId(), id, request.ChapterCount, request.WordCountPerChapter, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>生成分卷规划</summary>
    [HttpPost("{id:guid}/volumes")]
    public async Task<ActionResult<IReadOnlyList<NovelVolumeItem>>> GenerateVolumes(
        Guid id, GenerateVolumePlanRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.GenerateVolumePlanAsync(GetUserId(), id, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>获取分卷规划</summary>
    [HttpGet("{id:guid}/volumes")]
    public async Task<ActionResult<IReadOnlyList<NovelVolumeItem>>> GetVolumes(Guid id)
    {
        try
        {
            return Ok(await _novelService.GetVolumesAsync(GetUserId(), id));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>生成卷级 SKILL</summary>
    [HttpPost("{id:guid}/volumes/{volumeId:guid}/skill")]
    public async Task<ActionResult<string>> GenerateVolumeSkill(Guid id, Guid volumeId, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.GenerateVolumeSkillAsync(GetUserId(), id, volumeId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>按卷生成章节目录</summary>
    [HttpPost("{id:guid}/volumes/{volumeId:guid}/chapters")]
    public async Task<ActionResult<IReadOnlyList<NovelChapterItem>>> GenerateVolumeChapters(
        Guid id, Guid volumeId, GenerateVolumeChaptersRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.GenerateVolumeChaptersAsync(GetUserId(), id, volumeId, request.WordCountPerChapter, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number is 2628 or 8152)
        {
            return BadRequest(new { message = "章节标题或简介格式异常导致写入失败，请重启 API 后重试。" });
        }
    }

    /// <summary>获取章节列表</summary>
    [HttpGet("{id:guid}/chapters")]
    public async Task<ActionResult<IReadOnlyList<NovelChapterItem>>> GetChapters(Guid id)
    {
        return Ok(await _novelService.GetChaptersAsync(GetUserId(), id));
    }

    /// <summary>修复本卷章节目录标题（去除「结尾」等 AI 结构词，重新规范化）</summary>
    [HttpPost("{id:guid}/volumes/{volumeId:guid}/renormalize-chapters")]
    public async Task<ActionResult<IReadOnlyList<NovelChapterItem>>> RenormalizeVolumeChapters(
        Guid id, Guid volumeId)
    {
        try
        {
            return Ok(await _novelService.RenormalizeVolumeChaptersAsync(GetUserId(), id, volumeId));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>删除章节目录（不含已发布成品；会同时删除正文草稿）</summary>
    [HttpDelete("{id:guid}/chapters/{chapterId:guid}")]
    public async Task<IActionResult> DeleteChapter(Guid id, Guid chapterId)
    {
        try
        {
            var deleted = await _novelService.DeleteChapterAsync(GetUserId(), id, chapterId);
            return deleted ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ─── 章节 SKILL ─────────────────────────────────────────

    /// <summary>获取章节 SKILL</summary>
    [HttpGet("{id:guid}/chapter-skill/{chapterId:guid}")]
    public async Task<ActionResult<string>> GetChapterSkill(Guid id, Guid chapterId, CancellationToken ct)
    {
        return Ok(await _novelService.GetChapterSkillAsync(GetUserId(), id, chapterId, ct));
    }

    /// <summary>生成章节 SKILL（基于历史章节内容动态演化）</summary>
    [HttpPost("{id:guid}/chapter-skill/{chapterId:guid}")]
    public async Task<ActionResult<string>> GenerateChapterSkill(Guid id, Guid chapterId, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.GenerateChapterSkillAsync(GetUserId(), id, chapterId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>更新章节 SKILL</summary>
    [HttpPut("{id:guid}/chapter-skill/{chapterId:guid}")]
    public async Task<ActionResult<string>> UpdateChapterSkill(Guid id, Guid chapterId, [FromBody] string content)
    {
        return Ok(await _novelService.UpdateChapterSkillAsync(GetUserId(), id, chapterId, content));
    }

    /// <summary>获取某章内容</summary>
    [HttpGet("{id:guid}/content/{chapterId:guid}")]
    public async Task<ActionResult<NovelContentItem>> GetContent(Guid id, Guid chapterId)
    {
        var content = await _novelService.GetChapterContentAsync(GetUserId(), id, chapterId);
        return content is null ? NotFound() : Ok(content);
    }

    /// <summary>检查章节是否违背世界观/角色/前文一致性</summary>
    [HttpPost("{id:guid}/content/{chapterId:guid}/consistency")]
    public async Task<ActionResult<ChapterConsistencyResult>> CheckConsistency(Guid id, Guid chapterId, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.CheckChapterConsistencyAsync(GetUserId(), id, chapterId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>润色章节，去除 AI 味并满足最少目标字数</summary>
    [HttpPost("{id:guid}/content/{chapterId:guid}/polish")]
    public async Task<ActionResult<ChapterPolishResult>> PolishChapter(
        Guid id, Guid chapterId, PolishChapterRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.PolishChapterAsync(GetUserId(), id, chapterId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>批量识别章节错别字</summary>
    [HttpPost("{id:guid}/typos/detect")]
    public async Task<ActionResult<DetectTyposBatchResult>> DetectTypos(
        Guid id, DetectTyposRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.DetectTyposAsync(GetUserId(), id, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>应用用户确认的错别字替换</summary>
    [HttpPost("{id:guid}/typos/apply")]
    public async Task<ActionResult<ApplyTypoFixesResult>> ApplyTypoFixes(
        Guid id, ApplyTypoFixesRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.ApplyTypoFixesAsync(GetUserId(), id, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>批量校验章节敏感词</summary>
    [HttpPost("{id:guid}/sensitive-words/check")]
    public async Task<ActionResult<CheckSensitiveWordsBatchResult>> CheckSensitiveWords(
        Guid id, CheckSensitiveWordsRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.CheckSensitiveWordsAsync(GetUserId(), id, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>应用用户确认的敏感词替换</summary>
    [HttpPost("{id:guid}/sensitive-words/apply")]
    public async Task<ActionResult<ApplySensitiveWordFixesResult>> ApplySensitiveWordFixes(
        Guid id, ApplySensitiveWordFixesRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.ApplySensitiveWordFixesAsync(GetUserId(), id, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ─── SKILL 管理 ─────────────────────────────────────────

    /// <summary>获取 SKILL 内容</summary>
    [HttpGet("{id:guid}/skill")]
    public async Task<ActionResult<SkillDetail>> GetSkill(Guid id)
    {
        try
        {
            return Ok(await _novelService.GetSkillAsync(GetUserId(), id));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>更新/替换 SKILL</summary>
    [HttpPut("{id:guid}/skill")]
    public async Task<ActionResult<SkillDetail>> UpdateSkill(Guid id, SkillUpdateRequest request)
    {
        try
        {
            return Ok(await _novelService.UpdateSkillAsync(GetUserId(), id, request));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>从关键词生成 SKILL</summary>
    [HttpPost("{id:guid}/skill/generate")]
    public async Task<ActionResult<SkillDetail>> GenerateSkill(
        Guid id, [FromBody] string keywords, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.GenerateSkillFromKeywordsAsync(GetUserId(), id, keywords, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>组合多个 SKILL</summary>
    [HttpPost("{id:guid}/skill/combine")]
    public async Task<ActionResult<SkillDetail>> CombineSkills(Guid id, SkillCombineRequest request)
    {
        try
        {
            return Ok(await _novelService.CombineSkillsAsync(GetUserId(), id, request));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ─── 发布 ─────────────────────────────────────────────

    /// <summary>组装并发布成品</summary>
    [HttpPost("{id:guid}/publish")]
    public async Task<ActionResult<PublishResult>> Publish(Guid id, CancellationToken ct)
    {
        try
        {
            var result = await _novelService.PublishAsync(GetUserId(), id, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>导出 Markdown/TXT</summary>
    [HttpPost("{id:guid}/exports")]
    public async Task<ActionResult<NovelExportResult>> Export(Guid id, NovelExportRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _novelService.ExportAsync(GetUserId(), id, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>获取导出记录</summary>
    [HttpGet("{id:guid}/exports")]
    public async Task<ActionResult<IReadOnlyList<NovelExportResult>>> GetExports(Guid id)
    {
        try
        {
            return Ok(await _novelService.GetExportsAsync(GetUserId(), id));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>下载导出文件</summary>
    [HttpGet("{id:guid}/exports/{exportId:guid}/download")]
    public async Task<IActionResult> DownloadExport(Guid id, Guid exportId)
    {
        var export = await _novelService.GetExportAsync(GetUserId(), id, exportId);
        if (export is null) return NotFound();

        var filePath = ResolvePhysicalPath(export.FilePath);
        if (!System.IO.File.Exists(filePath)) return NotFound();

        var contentType = export.Format == "txt" ? "text/plain" : "text/markdown";
        return PhysicalFile(filePath, contentType, export.FileName);
    }

    private string ResolvePhysicalPath(string path) =>
        Path.IsPathRooted(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(_environment.ContentRootPath, path));

    /// <summary>获取每日章节正文生成统计（热力图数据）</summary>
    [HttpGet("stats/daily-generation")]
    public async Task<ActionResult<NovelDailyGenerationStatsResult>> GetDailyGenerationStats(
        [FromQuery] int days = 365,
        CancellationToken ct = default)
    {
        return Ok(await _novelService.GetDailyGenerationStatsAsync(GetUserId(), days, ct));
    }

    // ─── 生成任务（中断/续跑） ─────────────────────────────

    /// <summary>获取当前用户的小说生成任务列表</summary>
    [HttpGet("jobs")]
    public async Task<ActionResult<IReadOnlyList<NovelJobItem>>> ListJobs(
        [FromQuery] Guid? novelId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromServices] INovelJobService jobService = null!,
        CancellationToken ct = default)
    {
        return Ok(await jobService.ListJobsAsync(GetUserId(), novelId, page, pageSize, ct));
    }

    /// <summary>获取单个任务详情</summary>
    [HttpGet("jobs/{jobId:guid}")]
    public async Task<ActionResult<NovelJobItem>> GetJob(
        Guid jobId,
        [FromServices] INovelJobService jobService,
        CancellationToken ct)
    {
        var job = await jobService.GetJobAsync(GetUserId(), jobId, ct);
        return job is null ? NotFound() : Ok(job);
    }

    /// <summary>获取项目下可续跑的活跃任务</summary>
    [HttpGet("{id:guid}/jobs/active")]
    public async Task<ActionResult<NovelJobItem?>> GetActiveJob(
        Guid id, [FromQuery] string jobType,
        [FromServices] INovelJobService jobService,
        CancellationToken ct)
    {
        var job = await jobService.GetActiveJobAsync(GetUserId(), id, jobType, ct);
        return Ok(job);
    }

    /// <summary>删除已暂停/失败的任务（参考库解析会重置为待解析）</summary>
    [HttpDelete("jobs/{jobId:guid}")]
    public async Task<IActionResult> DeleteJob(
        Guid jobId,
        [FromServices] INovelJobService jobService,
        [FromServices] NovelJobRegistry jobRegistry,
        CancellationToken ct)
    {
        try
        {
            jobRegistry.TryCancel(jobId);
            await jobService.DeleteJobAsync(GetUserId(), jobId, ct);
            return Ok(new { message = "任务已删除" });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ─── 写作配置 ─────────────────────────────────────────

    /// <summary>获取写作系统配置</summary>
    [HttpGet("settings/writing")]
    [RequirePermission(RbacPermissions.WritingSettingsRead)]
    public ActionResult<NovelWritingSettings> GetWritingSettings(
        [FromServices] INovelWritingSettingsService settingsService)
    {
        return Ok(settingsService.GetSettings());
    }

    /// <summary>更新写作系统配置</summary>
    [HttpPut("settings/writing")]
    [RequirePermission(RbacPermissions.WritingSettingsWrite)]
    public async Task<ActionResult<NovelWritingSettings>> UpdateWritingSettings(
        UpdateNovelWritingSettingsRequest request,
        [FromServices] INovelWritingSettingsService settingsService,
        CancellationToken ct)
    {
        if (request.ChapterAnalysisConcurrency < 1 || request.ChapterAnalysisConcurrency > 8)
        {
            return BadRequest(new { message = "参考库解析并发量需在 1~8 之间。" });
        }

        if (!string.IsNullOrWhiteSpace(request.ExportDirectory))
        {
            try
            {
                _ = Path.GetFullPath(request.ExportDirectory.Trim());
            }
            catch
            {
                return BadRequest(new { message = "导出目录路径无效，请填写服务端可访问的绝对路径。" });
            }
        }

        if (!string.IsNullOrWhiteSpace(request.QimaoBrowserPublishPayloadDirectory))
        {
            try
            {
                _ = Path.GetFullPath(request.QimaoBrowserPublishPayloadDirectory.Trim());
            }
            catch
            {
                return BadRequest(new { message = "七猫发布载荷目录路径无效，请填写绝对路径。" });
            }
        }

        if (!string.IsNullOrWhiteSpace(request.QimaoBrowserPublishToolDirectory))
        {
            try
            {
                _ = Path.GetFullPath(request.QimaoBrowserPublishToolDirectory.Trim());
            }
            catch
            {
                return BadRequest(new { message = "七猫 Playwright 工具目录路径无效，请填写绝对路径。" });
            }
        }

        try
        {
            var updated = await settingsService.UpdateSettingsAsync(request, ct);
            return Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ─── Helper ───────────────────────────────────────────

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
