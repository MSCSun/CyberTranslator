namespace CyberTranslator.Api.Services.Music;

public sealed record LyricsStructurePlan(
    int TargetDurationSeconds,
    int MinimumLines,
    int MinimumChars,
    string StructureDescription,
    string PacingNotes);

public static class MusicLyricsStructure
{
    public static LyricsStructurePlan PlanForDuration(int? targetDurationSeconds)
    {
        var duration = Math.Clamp(targetDurationSeconds ?? 180, 30, 360);
        var minimumLines = EstimateMinimumLines(duration);
        var minimumChars = EstimateMinimumChars(duration);

        return duration switch
        {
            <= 90 => new LyricsStructurePlan(
                duration,
                minimumLines,
                minimumChars,
                """
                [Verse 1]（4-6 行）
                [Chorus]（4-6 行，含重复句）
                [Verse 2]（4-6 行）
                [Chorus]（完整重复，可微调 1-2 句）
                """,
                "短歌结构，副歌至少完整出现 2 次。"),

            <= 150 => new LyricsStructurePlan(
                duration,
                minimumLines,
                minimumChars,
                """
                [Verse 1]（4-6 行）
                [Chorus]（4-6 行）
                [Verse 2]（4-6 行）
                [Chorus]（完整重复）
                [Bridge]（3-5 行，情绪转折）
                [Chorus]（最终重复，可加强 1-2 句）
                """,
                "标准流行结构，Bridge 后必须再进一次副歌。"),

            <= 210 => new LyricsStructurePlan(
                duration,
                minimumLines,
                minimumChars,
                """
                [Verse 1]（4-6 行）
                [Chorus]（4-6 行）
                [Verse 2]（4-6 行）
                [Chorus]（完整重复）
                [Verse 3]（4-6 行，推进叙事）
                [Chorus]（完整重复）
                [Bridge]（3-5 行）
                [Chorus]（最终重复）
                [Outro]（2-4 行，收束）
                """,
                "中长歌结构，至少 3 段主歌 + 3 次副歌，不可省略 Outro。"),

            <= 270 => new LyricsStructurePlan(
                duration,
                minimumLines,
                minimumChars,
                """
                [Verse 1]（4-6 行）
                [Pre-Chorus]（2-4 行，可选）
                [Chorus]（4-6 行）
                [Verse 2]（4-6 行）
                [Chorus]（完整重复）
                [Verse 3]（4-6 行）
                [Chorus]（完整重复）
                [Bridge]（4-6 行）
                [Verse 4]（3-5 行，可选，补充叙事）
                [Chorus]（完整重复）
                [Outro]（2-4 行）
                """,
                "长歌结构，副歌至少 4 次；每段主歌要有新信息，禁止重复凑字。"),

            _ => new LyricsStructurePlan(
                duration,
                minimumLines,
                minimumChars,
                """
                [Intro]（2-3 行哼唱/氛围句，可选）
                [Verse 1]（5-7 行）
                [Chorus]（5-7 行）
                [Verse 2]（5-7 行）
                [Chorus]（完整重复）
                [Verse 3]（5-7 行）
                [Chorus]（完整重复）
                [Bridge]（4-6 行）
                [Verse 4]（4-6 行）
                [Chorus]（完整重复）
                [Verse 5]（3-5 行，可选）
                [Chorus]（最终重复，可升维情绪）
                [Outro]（3-5 行）
                """,
                "超长歌结构（约 4-6 分钟可唱满），副歌至少 5 次；段落齐全，禁止只写一段主歌一段副歌。")
        };
    }

    private static int EstimateMinimumLines(int durationSeconds) =>
        Math.Max(16, (int)Math.Round(durationSeconds / 3.8));

    private static int EstimateMinimumChars(int durationSeconds) =>
        Math.Max(280, (int)Math.Round(durationSeconds * 2.8));
}
