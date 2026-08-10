using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;
using SqlSugar;

namespace CyberTranslator.Api.Services.ExternalAgent;

public interface IExternalAgentService
{
    Task<ExternalAgentSettingsDto> GetSettingsAsync(CancellationToken ct);
    Task<ExternalAgentSettingsDto> UpdateSettingsAsync(UpdateExternalAgentSettingsRequest request, CancellationToken ct);
    Task<ExternalAgentJobDto> CreateJobAsync(Guid userId, CreateExternalAgentJobRequest request, CancellationToken ct);
    Task<IReadOnlyList<ExternalAgentJobDto>> ListJobsAsync(Guid userId, int take, CancellationToken ct);
    Task<ExternalAgentJobDto?> GetJobAsync(Guid userId, Guid jobId, CancellationToken ct);
    Task<ExternalAgentResultDto?> GetResultAsync(Guid userId, Guid jobId, CancellationToken ct);
}

public sealed class ExternalAgentService : IExternalAgentService
{
    private readonly ISqlSugarClient _db;
    private readonly ExternalAgentOptions _defaults;
    private readonly ILogger<ExternalAgentService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;

    public ExternalAgentService(
        ISqlSugarClient db,
        IOptions<ExternalAgentOptions> options,
        ILogger<ExternalAgentService> logger,
        IServiceScopeFactory scopeFactory)
    {
        _db = db;
        _defaults = options.Value;
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    public async Task<ExternalAgentSettingsDto> GetSettingsAsync(CancellationToken ct)
    {
        var merged = await ResolveConfigAsync(ct);
        return ToSettingsDto(merged);
    }

    public async Task<ExternalAgentSettingsDto> UpdateSettingsAsync(
        UpdateExternalAgentSettingsRequest request,
        CancellationToken ct)
    {
        var row = await _db.Queryable<ExternalAgentSettingsEntity>()
            .InSingleAsync("default") ?? new ExternalAgentSettingsEntity { Id = "default" };

        if (request.PythonPath is not null) row.PythonPath = request.PythonPath.Trim();
        if (request.ScriptPath is not null) row.ScriptPath = request.ScriptPath.Trim();
        if (request.CursorHome is not null) row.CursorHome = request.CursorHome.Trim();
        if (request.RelayExe is not null) row.RelayExe = request.RelayExe.Trim();
        if (request.OutputRoot is not null) row.OutputRoot = request.OutputRoot.Trim();
        if (request.Model is not null) row.Model = request.Model.Trim();
        if (request.TimeoutSeconds is not null) row.TimeoutSeconds = Math.Clamp(request.TimeoutSeconds.Value, 60, 7200);
        if (request.StartCursor is not null) row.StartCursor = request.StartCursor.Value;
        if (request.CursorApiKey is not null)
        {
            var key = request.CursorApiKey.Trim();
            if (key.Length > 0) row.CursorApiKey = key;
        }

        row.UpdatedAt = DateTime.UtcNow;
        var exists = await _db.Queryable<ExternalAgentSettingsEntity>().AnyAsync(x => x.Id == "default");
        if (exists) await _db.Updateable(row).ExecuteCommandAsync();
        else await _db.Insertable(row).ExecuteCommandAsync();

        return ToSettingsDto(await ResolveConfigAsync(ct));
    }

    public async Task<ExternalAgentJobDto> CreateJobAsync(
        Guid userId,
        CreateExternalAgentJobRequest request,
        CancellationToken ct)
    {
        var prompt = (request.Prompt ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(prompt))
            throw new InvalidOperationException("需求内容不能为空");

        var cfg = await ResolveConfigAsync(ct);
        if (string.IsNullOrWhiteSpace(cfg.ScriptPath) || !File.Exists(cfg.ScriptPath))
            throw new InvalidOperationException($"脚本不存在，请先在设置中配置 ScriptPath：{cfg.ScriptPath}");

        var job = new ExternalAgentJobEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = string.IsNullOrWhiteSpace(request.Title) ? Truncate(prompt, 40) : request.Title!.Trim(),
            Prompt = prompt,
            Status = ExternalAgentJobStatus.Pending,
            ResultUrl = null,
            CreatedAt = DateTime.UtcNow
        };
        job.ResultUrl = $"/api/external-agent/jobs/{job.Id}/result";
        await _db.Insertable(job).ExecuteCommandAsync();

        _ = Task.Run(() => RunJobSafeAsync(job.Id), CancellationToken.None);
        return Map(job);
    }

    public async Task<IReadOnlyList<ExternalAgentJobDto>> ListJobsAsync(Guid userId, int take, CancellationToken ct)
    {
        take = Math.Clamp(take, 1, 100);
        var rows = await _db.Queryable<ExternalAgentJobEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .Take(take)
            .ToListAsync();
        return rows.Select(Map).ToList();
    }

    public async Task<ExternalAgentJobDto?> GetJobAsync(Guid userId, Guid jobId, CancellationToken ct)
    {
        var row = await _db.Queryable<ExternalAgentJobEntity>()
            .Where(x => x.Id == jobId && x.UserId == userId)
            .FirstAsync();
        return row is null ? null : Map(row);
    }

    public async Task<ExternalAgentResultDto?> GetResultAsync(Guid userId, Guid jobId, CancellationToken ct)
    {
        var row = await _db.Queryable<ExternalAgentJobEntity>()
            .Where(x => x.Id == jobId && x.UserId == userId)
            .FirstAsync();
        if (row is null) return null;

        string? content = null;
        if (!string.IsNullOrWhiteSpace(row.ResultPath) && File.Exists(row.ResultPath))
        {
            content = await File.ReadAllTextAsync(row.ResultPath, Encoding.UTF8, ct);
        }

        return new ExternalAgentResultDto(row.Id, content, row.ResultPath, row.ResultUrl);
    }

    private async Task RunJobSafeAsync(Guid jobId)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ISqlSugarClient>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<ExternalAgentService>>();
            var defaults = scope.ServiceProvider.GetRequiredService<IOptions<ExternalAgentOptions>>().Value;

            var job = await db.Queryable<ExternalAgentJobEntity>().InSingleAsync(jobId);
            if (job is null) return;

            var cfg = await ResolveConfigAsync(db, defaults, CancellationToken.None);
            job.Status = ExternalAgentJobStatus.Running;
            job.StartedAt = DateTime.UtcNow;
            await db.Updateable(job).ExecuteCommandAsync();

            var promptFile = Path.Combine(cfg.OutputRoot, job.Id.ToString("N"), "input", "prompt.md");
            Directory.CreateDirectory(Path.GetDirectoryName(promptFile)!);
            await File.WriteAllTextAsync(promptFile, job.Prompt, Encoding.UTF8);

            var args = new StringBuilder();
            args.Append('"').Append(cfg.ScriptPath).Append('"');
            args.Append(" --job-id ").Append(job.Id.ToString("N"));
            args.Append(" --prompt-file ").Append('"').Append(promptFile).Append('"');
            args.Append(" --cursor-home ").Append('"').Append(cfg.CursorHome).Append('"');
            args.Append(" --relay-exe ").Append('"').Append(cfg.RelayExe).Append('"');
            args.Append(" --output-root ").Append('"').Append(cfg.OutputRoot).Append('"');
            args.Append(" --model ").Append('"').Append(cfg.Model).Append('"');
            if (cfg.StartCursor) args.Append(" --start-cursor");
            if (!string.IsNullOrWhiteSpace(cfg.CursorApiKey))
                args.Append(" --api-key ").Append('"').Append(cfg.CursorApiKey).Append('"');

            var psi = new ProcessStartInfo
            {
                FileName = cfg.PythonPath,
                Arguments = args.ToString(),
                WorkingDirectory = Path.GetDirectoryName(cfg.ScriptPath) ?? Environment.CurrentDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            if (!string.IsNullOrWhiteSpace(cfg.CursorApiKey))
                psi.Environment["CURSOR_API_KEY"] = cfg.CursorApiKey;

            using var proc = new Process { StartInfo = psi };
            var stdout = new StringBuilder();
            var stderr = new StringBuilder();
            proc.OutputDataReceived += (_, e) => { if (e.Data is not null) stdout.AppendLine(e.Data); };
            proc.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.AppendLine(e.Data); };

            if (!proc.Start())
                throw new InvalidOperationException("无法启动 Python 进程");

            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            var completed = await Task.Run(() => proc.WaitForExit(cfg.TimeoutSeconds * 1000));
            if (!completed)
            {
                try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
                throw new TimeoutException($"脚本超时（{cfg.TimeoutSeconds}s）");
            }

            var outText = stdout.ToString().Trim();
            job.RawStdout = outText;
            if (stderr.Length > 0)
                logger.LogWarning("External agent stderr for {JobId}: {Err}", jobId, Truncate(stderr.ToString(), 2000));

            var jsonLine = outText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .LastOrDefault(l => l.StartsWith('{'));
            if (string.IsNullOrWhiteSpace(jsonLine))
                throw new InvalidOperationException($"脚本未返回 JSON。stdout={Truncate(outText, 500)} stderr={Truncate(stderr.ToString(), 500)}");

            using var doc = JsonDocument.Parse(jsonLine);
            var root = doc.RootElement;
            var ok = root.TryGetProperty("ok", out var okEl) && okEl.GetBoolean();
            if (!ok)
            {
                var err = root.TryGetProperty("error", out var errEl) ? errEl.GetString() : "脚本返回失败";
                throw new InvalidOperationException(err ?? "脚本返回失败");
            }

            job.ResultPath = root.TryGetProperty("resultPath", out var rp) ? rp.GetString() : null;
            job.ResultDir = root.TryGetProperty("resultDir", out var rd) ? rd.GetString() : null;
            job.ResultUrl = $"/api/external-agent/jobs/{job.Id}/result";
            job.Status = ExternalAgentJobStatus.Succeeded;
            job.FinishedAt = DateTime.UtcNow;
            job.Error = null;
            await db.Updateable(job).ExecuteCommandAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "External agent job {JobId} failed", jobId);
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ISqlSugarClient>();
                var job = await db.Queryable<ExternalAgentJobEntity>().InSingleAsync(jobId);
                if (job is null) return;
                job.Status = ExternalAgentJobStatus.Failed;
                job.Error = Truncate(ex.Message, 2000);
                job.FinishedAt = DateTime.UtcNow;
                await db.Updateable(job).ExecuteCommandAsync();
            }
            catch (Exception updateEx)
            {
                _logger.LogError(updateEx, "Failed to mark job {JobId} as failed", jobId);
            }
        }
    }

    private async Task<ResolvedConfig> ResolveConfigAsync(CancellationToken ct)
        => await ResolveConfigAsync(_db, _defaults, ct);

    private static async Task<ResolvedConfig> ResolveConfigAsync(
        ISqlSugarClient db,
        ExternalAgentOptions defaults,
        CancellationToken ct)
    {
        var row = await db.Queryable<ExternalAgentSettingsEntity>().InSingleAsync("default");
        return new ResolvedConfig(
            PythonPath: FirstNonEmpty(row?.PythonPath, defaults.PythonPath) ?? "python",
            ScriptPath: FirstNonEmpty(row?.ScriptPath, defaults.ScriptPath) ?? "",
            CursorHome: FirstNonEmpty(row?.CursorHome, defaults.CursorHome) ?? @"D:\cursor3.5",
            RelayExe: FirstNonEmpty(row?.RelayExe, defaults.RelayExe) ?? @"D:\cursor-windows\版本3\续杯工具.exe",
            OutputRoot: FirstNonEmpty(row?.OutputRoot, defaults.OutputRoot) ?? @"D:\cursor-jobs",
            CursorApiKey: FirstNonEmpty(row?.CursorApiKey, defaults.CursorApiKey) ?? "",
            Model: FirstNonEmpty(row?.Model, defaults.Model) ?? "composer-2.5",
            TimeoutSeconds: row?.TimeoutSeconds ?? defaults.TimeoutSeconds,
            StartCursor: row?.StartCursor ?? defaults.StartCursor);
    }

    private static ExternalAgentSettingsDto ToSettingsDto(ResolvedConfig cfg) =>
        new(
            cfg.PythonPath,
            cfg.ScriptPath,
            cfg.CursorHome,
            cfg.RelayExe,
            cfg.OutputRoot,
            MaskKey(cfg.CursorApiKey),
            !string.IsNullOrWhiteSpace(cfg.CursorApiKey),
            cfg.Model,
            cfg.TimeoutSeconds,
            cfg.StartCursor);

    private static ExternalAgentJobDto Map(ExternalAgentJobEntity e) =>
        new(
            e.Id,
            e.Title,
            e.Prompt,
            e.Status,
            ExternalAgentJobStatus.Label(e.Status),
            e.ResultPath,
            e.ResultDir,
            e.ResultUrl ?? $"/api/external-agent/jobs/{e.Id}/result",
            e.Error,
            e.CreatedAt,
            e.StartedAt,
            e.FinishedAt);

    private static string MaskKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        if (key.Length <= 8) return "****";
        return key[..4] + "****" + key[^4..];
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var v in values)
        {
            if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
        }
        return null;
    }

    private static string Truncate(string text, int max)
        => text.Length <= max ? text : text[..max] + "…";

    private sealed record ResolvedConfig(
        string PythonPath,
        string ScriptPath,
        string CursorHome,
        string RelayExe,
        string OutputRoot,
        string CursorApiKey,
        string Model,
        int TimeoutSeconds,
        bool StartCursor);
}
