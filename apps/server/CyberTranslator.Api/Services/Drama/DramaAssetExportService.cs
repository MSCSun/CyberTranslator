using CyberTranslator.Infrastructure.Abstractions;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama;

/// <summary>漫剧素材库：按镜打包 keyframe / clip / TTS / SFX，支持整集或单镜 ZIP。</summary>
public interface IDramaAssetExportService
{
    Task<DramaMaterialManifest?> BuildManifestAsync(
        Guid userId, Guid projectId, Guid episodeId, CancellationToken ct);

    Task<(Stream Stream, string FileName)?> OpenMaterialsZipAsync(
        Guid userId, Guid projectId, Guid episodeId, int? shotIndex, CancellationToken ct);
}

public sealed class DramaAssetExportService : IDramaAssetExportService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IDramaStore _store;
    private readonly DramaOptions _options;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<DramaAssetExportService> _logger;

    public DramaAssetExportService(
        IDramaStore store,
        IOptions<DramaOptions> options,
        IWebHostEnvironment environment,
        ILogger<DramaAssetExportService> logger)
    {
        _store = store;
        _options = options.Value;
        _environment = environment;
        _logger = logger;
    }

    public async Task<DramaMaterialManifest?> BuildManifestAsync(
        Guid userId, Guid projectId, Guid episodeId, CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId);
        if (project is null) return null;
        var episode = await _store.FindEpisodeAsync(projectId, episodeId);
        if (episode is null) return null;

        var script = DramaScriptJson.Deserialize(episode.ScriptJson);
        var episodeDir = GetEpisodeDirectory(projectId, episodeId);
        var shots = new List<DramaMaterialShotItem>();
        var characters = new List<DramaMaterialFileItem>();

        if (script is not null)
        {
            foreach (var shot in script.Shots.OrderBy(s => s.Index))
            {
                shots.Add(BuildShotItem(episodeDir, shot));
            }

            foreach (var c in script.Characters)
            {
                foreach (var p in c.ReferenceImagePaths ?? Array.Empty<string>())
                {
                    if (string.IsNullOrWhiteSpace(p)) continue;
                    var full = Resolve(episodeDir, p);
                    characters.Add(new DramaMaterialFileItem(
                        p.Replace('\\', '/'), Path.GetFileName(p), File.Exists(full)));
                }
            }
        }

        return new DramaMaterialManifest(
            project.Title,
            episode.Title,
            episodeId,
            script is not null,
            shots,
            characters,
            File.Exists(Path.Combine(episodeDir, "final_bgm.mp4"))
                || File.Exists(Path.Combine(episodeDir, "final.mp4")),
            File.Exists(Path.Combine(episodeDir, "subtitles.srt")));
    }

    public async Task<(Stream Stream, string FileName)?> OpenMaterialsZipAsync(
        Guid userId, Guid projectId, Guid episodeId, int? shotIndex, CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId);
        if (project is null) return null;
        var episode = await _store.FindEpisodeAsync(projectId, episodeId);
        if (episode is null) return null;

        var script = DramaScriptJson.Deserialize(episode.ScriptJson);
        var episodeDir = GetEpisodeDirectory(projectId, episodeId);
        Directory.CreateDirectory(episodeDir);

        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var root = shotIndex is null
                ? SanitizeName($"{episode.Title}-materials")
                : SanitizeName($"{episode.Title}-shot-{shotIndex.Value:000}");

            WriteText(zip, $"{root}/README.txt", BuildReadme(project.Title, episode.Title, shotIndex));

            if (script is null)
            {
                WriteText(zip, $"{root}/NOTE.txt", "当前剧集尚无剧本。请先生成剧本后再导出素材。");
            }
            else
            {
                if (shotIndex is null)
                {
                    WriteText(zip, $"{root}/script.json", DramaScriptJson.Serialize(script));
                    WriteText(zip, $"{root}/script.md", DramaScriptJson.ToMarkdown(script));
                }

                var shotList = script.Shots
                    .Where(s => shotIndex is null || s.Index == shotIndex.Value)
                    .OrderBy(s => s.Index)
                    .ToList();

                if (shotIndex.HasValue && shotList.Count == 0)
                    throw new InvalidOperationException($"镜号 {shotIndex.Value} 不存在。");

                foreach (var shot in shotList)
                {
                    var folder = shotIndex is null
                        ? $"{root}/shots/{shot.Index:000}"
                        : root;

                    var meta = new
                    {
                        shot.Index,
                        shot.DurationSec,
                        shot.Narration,
                        shot.Dialogue,
                        shot.VisualPrompt,
                        shot.ShotSize,
                        shot.CameraMove,
                        shot.Sfx,
                        shot.CharacterNames,
                        keyframePath = shot.KeyframePath,
                        clipPath = shot.ClipPath,
                        ttsPath = RelTts(shot.Index),
                        sfxPath = RelSfx(shot.Index)
                    };
                    WriteText(zip, $"{folder}/meta.json", JsonSerializer.Serialize(meta, JsonOpts));

                    TryAddFile(zip, episodeDir, shot.KeyframePath, $"{folder}/frame{Ext(shot.KeyframePath, ".png")}");
                    TryAddFile(zip, episodeDir, shot.ClipPath, $"{folder}/clip.mp4");
                    TryAddFile(zip, episodeDir, RelTts(shot.Index), $"{folder}/tts.wav");
                    TryAddFile(zip, episodeDir, RelSfx(shot.Index), $"{folder}/sfx.wav");
                }

                if (shotIndex is null)
                {
                    foreach (var c in script.Characters)
                    {
                        var safe = DramaPromptBuilder.SafeCharacterFolderName(c.Name);
                        foreach (var p in c.ReferenceImagePaths ?? Array.Empty<string>())
                        {
                            if (string.IsNullOrWhiteSpace(p)) continue;
                            var name = Path.GetFileName(p.Replace('\\', '/'));
                            TryAddFile(zip, episodeDir, p, $"{root}/characters/{safe}/{name}");
                        }
                    }

                    TryAddFile(zip, episodeDir, "subtitles.srt", $"{root}/subtitles.srt");
                    if (File.Exists(Path.Combine(episodeDir, "final_bgm.mp4")))
                        TryAddFile(zip, episodeDir, "final_bgm.mp4", $"{root}/final_bgm.mp4");
                    else if (File.Exists(Path.Combine(episodeDir, "final.mp4")))
                        TryAddFile(zip, episodeDir, "final.mp4", $"{root}/final.mp4");
                }
            }
        }

        ms.Position = 0;
        _logger.LogInformation(
            "导出漫剧素材包 project={ProjectId} episode={EpisodeId} shot={Shot} bytes={Bytes}",
            projectId, episodeId, shotIndex?.ToString() ?? "all", ms.Length);

        var fileName = shotIndex is null
            ? $"{SanitizeName(episode.Title)}-materials.zip"
            : $"{SanitizeName(episode.Title)}-shot-{shotIndex.Value:000}.zip";
        return (ms, fileName);
    }

    private string GetEpisodeDirectory(Guid projectId, Guid episodeId)
    {
        var root = _options.StorageRoot;
        if (!Path.IsPathRooted(root))
            root = Path.Combine(_environment.ContentRootPath, root);
        return Path.Combine(root, projectId.ToString("N"), episodeId.ToString("N"));
    }

    private static DramaMaterialShotItem BuildShotItem(string episodeDir, DramaScriptShot shot)
    {
        var files = new List<DramaMaterialFileItem>();
        void Add(string? rel, string role)
        {
            if (string.IsNullOrWhiteSpace(rel)) return;
            var full = Resolve(episodeDir, rel);
            files.Add(new DramaMaterialFileItem(rel.Replace('\\', '/'), role, File.Exists(full)));
        }

        Add(shot.KeyframePath, "keyframe");
        Add(shot.ClipPath, "clip");
        Add(RelTts(shot.Index), "tts");
        Add(RelSfx(shot.Index), "sfx");

        return new DramaMaterialShotItem(
            shot.Index,
            shot.DurationSec,
            shot.Narration,
            !string.IsNullOrWhiteSpace(shot.KeyframePath) && File.Exists(Resolve(episodeDir, shot.KeyframePath!)),
            !string.IsNullOrWhiteSpace(shot.ClipPath) && File.Exists(Resolve(episodeDir, shot.ClipPath!)),
            File.Exists(Resolve(episodeDir, RelTts(shot.Index))),
            File.Exists(Resolve(episodeDir, RelSfx(shot.Index))),
            files);
    }

    internal static string RelTts(int index) => $"audio/tts_{index:000}.wav";
    internal static string RelSfx(int index) => $"sfx/sfx_{index:000}.wav";

    private static string Resolve(string episodeDir, string relativePath)
    {
        if (Path.IsPathRooted(relativePath) && File.Exists(relativePath)) return relativePath;
        return Path.GetFullPath(Path.Combine(episodeDir, relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static void TryAddFile(ZipArchive zip, string episodeDir, string? relativePath, string entryName)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return;
        var full = Resolve(episodeDir, relativePath);
        if (!File.Exists(full)) return;
        zip.CreateEntryFromFile(full, entryName, CompressionLevel.Fastest);
    }

    private static void WriteText(ZipArchive zip, string entryName, string content)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.Fastest);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.Write(content);
    }

    private static string Ext(string? path, string fallback)
    {
        if (string.IsNullOrWhiteSpace(path)) return fallback;
        var e = Path.GetExtension(path);
        return string.IsNullOrWhiteSpace(e) ? fallback : e;
    }

    private static string SanitizeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "drama" : cleaned;
    }

    private static string BuildReadme(string projectTitle, string episodeTitle, int? shotIndex) =>
        $"""
        漫剧素材包
        ==========
        项目：{projectTitle}
        剧集：{episodeTitle}
        {(shotIndex is null ? "范围：整集全部镜头" : $"范围：第 {shotIndex.Value} 镜")}

        目录说明
        --------
        - script.json / script.md：完整剧本（仅整包）
        - characters/：人物库参考图
        - shots/NNN/：单镜素材
          - frame.*  分镜关键帧
          - clip.mp4 动态镜头
          - tts.wav  本镜配音
          - sfx.wav  本镜音效
          - meta.json 旁白/对白/提示词等元数据

        使用建议
        --------
        1. 用剪辑软件按 shots 序号导入，自行拼接转场
        2. 替换某一镜：只重生该镜动态/配音，再下载「单镜素材」覆盖即可
        3. 不必依赖系统自动成片
        """;
}
