using System.Text.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services;

public interface INovelWritingSettingsService
{
    NovelWritingSettings GetSettings();
    Task<NovelWritingSettings> UpdateSettingsAsync(UpdateNovelWritingSettingsRequest request, CancellationToken ct = default);
    string ResolveExportDirectory(Guid novelId);
    string ResolveQimaoBrowserPublishPayloadDirectory();
    string ResolveQimaoBrowserPublishToolDirectory();
}

public sealed class NovelWritingSettingsService : INovelWritingSettingsService
{
    private const int MinConcurrency = 1;
    private const int MaxConcurrency = 8;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly NovelOptions _defaults;
    private readonly string _settingsPath;
    private readonly string _defaultQimaoPayloadDir;
    private readonly string _defaultQimaoToolDir;
    private readonly ILogger<NovelWritingSettingsService> _logger;
    private readonly object _sync = new();
    private NovelWritingSettingsFile? _cachedFile;

    public NovelWritingSettingsService(
        IOptions<NovelOptions> options,
        IHostEnvironment hostEnvironment,
        ILogger<NovelWritingSettingsService> logger)
    {
        _defaults = options.Value;
        _logger = logger;
        var storageRoot = string.IsNullOrWhiteSpace(_defaults.StorageRoot)
            ? "storage/novel"
            : _defaults.StorageRoot;
        Directory.CreateDirectory(storageRoot);
        _settingsPath = Path.Combine(storageRoot, "writing-settings.json");

        _defaultQimaoPayloadDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads",
            "qimao-publish");
        _defaultQimaoToolDir = ResolveDefaultQimaoToolDirectory(hostEnvironment.ContentRootPath);
    }

    public NovelWritingSettings GetSettings()
    {
        lock (_sync)
        {
            return BuildSettings(LoadFileLocked());
        }
    }

    public Task<NovelWritingSettings> UpdateSettingsAsync(
        UpdateNovelWritingSettingsRequest request,
        CancellationToken ct = default)
    {
        var concurrency = Math.Clamp(request.ChapterAnalysisConcurrency, MinConcurrency, MaxConcurrency);

        lock (_sync)
        {
            var file = LoadFileLocked();
            file.ChapterAnalysisConcurrency = concurrency;

            if (request.ExportDirectory is not null)
            {
                file.ExportDirectory = NormalizeOptionalDirectory(request.ExportDirectory);
            }

            if (request.QimaoBrowserPublishPayloadDirectory is not null)
            {
                file.QimaoBrowserPublishPayloadDirectory =
                    NormalizeOptionalDirectory(request.QimaoBrowserPublishPayloadDirectory);
            }

            if (request.QimaoBrowserPublishToolDirectory is not null)
            {
                file.QimaoBrowserPublishToolDirectory =
                    NormalizeOptionalDirectory(request.QimaoBrowserPublishToolDirectory);
            }

            _cachedFile = file;
            var json = JsonSerializer.Serialize(file, JsonOptions);
            File.WriteAllText(_settingsPath, json);
            _logger.LogInformation(
                "Updated novel writing settings: concurrency={Concurrency}, exportDirectory={ExportDirectory}, qimaoPayloadDir={QimaoPayload}, qimaoToolDir={QimaoTool}",
                concurrency,
                file.ExportDirectory ?? "(default)",
                file.QimaoBrowserPublishPayloadDirectory ?? "(default)",
                file.QimaoBrowserPublishToolDirectory ?? "(default)");
            return Task.FromResult(BuildSettings(file));
        }
    }

    public string ResolveExportDirectory(Guid novelId)
    {
        lock (_sync)
        {
            var configured = LoadFileLocked().ExportDirectory;
            if (!string.IsNullOrWhiteSpace(configured))
            {
                var full = NormalizeDirectoryPath(configured);
                Directory.CreateDirectory(full);
                return full;
            }

            var fallback = Path.Combine(GetStorageRoot(), novelId.ToString(), "exports");
            Directory.CreateDirectory(fallback);
            return Path.GetFullPath(fallback);
        }
    }

    public string ResolveQimaoBrowserPublishPayloadDirectory()
    {
        lock (_sync)
        {
            var configured = LoadFileLocked().QimaoBrowserPublishPayloadDirectory;
            var full = string.IsNullOrWhiteSpace(configured)
                ? _defaultQimaoPayloadDir
                : NormalizeDirectoryPath(configured);
            Directory.CreateDirectory(full);
            return full;
        }
    }

    public string ResolveQimaoBrowserPublishToolDirectory()
    {
        lock (_sync)
        {
            var configured = LoadFileLocked().QimaoBrowserPublishToolDirectory;
            var full = string.IsNullOrWhiteSpace(configured)
                ? _defaultQimaoToolDir
                : NormalizeDirectoryPath(configured);
            if (!Directory.Exists(full))
            {
                throw new InvalidOperationException(
                    $"七猫 Playwright 工具目录不存在：{full}。请在写作配置 → 七猫中填写 tools/qimao-browser-publish 的绝对路径。");
            }

            return full;
        }
    }

    private NovelWritingSettingsFile LoadFileLocked()
    {
        if (_cachedFile is not null)
        {
            return _cachedFile;
        }

        if (!File.Exists(_settingsPath))
        {
            _cachedFile = new NovelWritingSettingsFile
            {
                ChapterAnalysisConcurrency = Math.Clamp(_defaults.ChapterAnalysisConcurrency, MinConcurrency, MaxConcurrency)
            };
            return _cachedFile;
        }

        try
        {
            var json = File.ReadAllText(_settingsPath);
            _cachedFile = JsonSerializer.Deserialize<NovelWritingSettingsFile>(json, JsonOptions)
                ?? new NovelWritingSettingsFile();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read writing settings file, using defaults");
            _cachedFile = new NovelWritingSettingsFile();
        }

        return _cachedFile;
    }

    private NovelWritingSettings BuildSettings(NovelWritingSettingsFile file)
    {
        var concurrency = file.ChapterAnalysisConcurrency
            ?? Math.Clamp(_defaults.ChapterAnalysisConcurrency, MinConcurrency, MaxConcurrency);
        concurrency = Math.Clamp(concurrency, MinConcurrency, MaxConcurrency);

        var exportDirectory = string.IsNullOrWhiteSpace(file.ExportDirectory)
            ? null
            : NormalizeDirectoryPath(file.ExportDirectory);
        var defaultExportHint = Path.Combine(GetStorageRoot(), "{小说ID}", "exports");

        var qimaoPayloadDirectory = string.IsNullOrWhiteSpace(file.QimaoBrowserPublishPayloadDirectory)
            ? null
            : NormalizeDirectoryPath(file.QimaoBrowserPublishPayloadDirectory);
        var qimaoToolDirectory = string.IsNullOrWhiteSpace(file.QimaoBrowserPublishToolDirectory)
            ? null
            : NormalizeDirectoryPath(file.QimaoBrowserPublishToolDirectory);

        return new NovelWritingSettings(
            concurrency,
            MinConcurrency,
            MaxConcurrency,
            _defaults.SampleFirstChapterCount,
            _defaults.SampleInterval,
            _defaults.MaxChaptersToAnalyze,
            exportDirectory,
            defaultExportHint,
            qimaoPayloadDirectory,
            _defaultQimaoPayloadDir,
            qimaoToolDirectory,
            _defaultQimaoToolDir);
    }

    private string GetStorageRoot()
    {
        var storageRoot = string.IsNullOrWhiteSpace(_defaults.StorageRoot)
            ? "storage/novel"
            : _defaults.StorageRoot;
        return Path.IsPathRooted(storageRoot)
            ? Path.GetFullPath(storageRoot)
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, storageRoot));
    }

    private static string? NormalizeOptionalDirectory(string? path)
    {
        if (path is null) return null;
        var trimmed = path.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : NormalizeDirectoryPath(trimmed);
    }

    private static string NormalizeDirectoryPath(string path)
    {
        var full = Path.GetFullPath(path.Trim());
        if (Path.GetPathRoot(full) is null)
        {
            throw new InvalidOperationException("目录必须是有效的绝对路径。");
        }

        return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static string ResolveDefaultQimaoToolDirectory(string contentRootPath)
    {
        var candidates = new[]
        {
            Path.GetFullPath(Path.Combine(contentRootPath, "..", "..", "..", "tools", "qimao-browser-publish")),
            Path.GetFullPath(Path.Combine(contentRootPath, "..", "..", "..", "..", "tools", "qimao-browser-publish")),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "tools", "qimao-browser-publish"))
        };

        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return candidates[0];
    }

    private sealed class NovelWritingSettingsFile
    {
        public int? ChapterAnalysisConcurrency { get; set; }
        public string? ExportDirectory { get; set; }
        public string? QimaoBrowserPublishPayloadDirectory { get; set; }
        public string? QimaoBrowserPublishToolDirectory { get; set; }
    }
}
