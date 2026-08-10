using System.Text.RegularExpressions;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public static class DramaSkillDefaults
{
    public const string DefaultName = "默认竖屏漫剧";

    public const string DefaultContent = """
        # 竖屏短剧漫剧 SKILL

        ## 创作定位
        竖屏 9:16 可观看短剧，目标 70-100 秒，每镜 7-10 秒，前 3 秒强钩子，后 1/3 情绪高潮。成片对标短剧可看性，去 AI 味。

        ## 剧本风格
        - 改编小说章节为原创短剧脚本，不逐句照搬原文
        - 旁白简洁，对白口语化，单镜头台词不超过 25 字
        - 每集 8-12 个镜头；禁止堆砌 3-4 秒碎镜头

        ## 视觉风格前缀
        国风动漫电影感，电影布光，竖屏构图，细节背景，9:16，无文字，无水印，无Logo

        ## 出图禁令
        - visualPrompt / imagePrompt 必须纯中文画面描述
        - 禁止出现任何文字、标题、字幕、招牌字、UI、水印描述
        - 画面只表现场景、人物、动作、光影与情绪

        ## 人物锁定写法
        - 每人必须有稳定中文外貌/服装/特征短句，跨镜头复用同一套描述
        - characterNames 必须来自人物表姓名，出图时人物锁定句放在风格前缀之后、场景描述之前
        - 情绪版只改表情与微动作，不改发型、服装、标志特征
        - 分镜关键帧优先引用人物库参考图，保证同一张脸

        ## 去 AI 味
        - 强调材质：布甲褶皱、金属反光、尘土、火光烟雾、皮肤微瑕
        - 避免塑料脸、过度磨皮、均匀假光、空洞表情
        - 构图可略不对称，保留景深与空气透视

        ## 音效
        - 每镜必须写具体 sfx（门响、脚步、风声、心跳、刀剑等），供后期合成
        - 高潮镜头加强紧张类音效

        ## 镜头语言
        - 开场：特写或冲击画面
        - 对话：过肩或半身
        - 情绪：特写
        - 转场：建立镜头
        - 景别与运镜分开写：shotSize / cameraMove

        ## 节奏
        可观看节奏，每镜7-10秒，前3秒钩子，后三分之一高潮

        ## 画幅
        aspect_ratio: 9:16
        """;

    /// <summary>三国古风短剧专用 Skill 内容（演示/历史题材）。</summary>
    public const string ThreeKingdomsName = "三国古风短剧";

    public const string ThreeKingdomsContent = """
        # 三国古风竖屏短剧 SKILL

        ## 创作定位
        三国历史传奇短剧，竖屏 9:16，目标 80-100 秒，每镜 7-10 秒。对标短剧节奏：强钩子、冲突递进、末段高潮，去 AI 塑料感。

        ## 题材约束
        - 人物以小说/人物库为准（如关羽、刘备、曹操等），外貌服装必须跨镜头一致
        - 服装兵器符合汉末三国意象：甲胄、战袍、青龙刀、红缨枪、旌旗、城门、营帐
        - 禁止现代物件、现代发型、现代字体招牌

        ## 剧本风格
        - 旁白像说书人但短；对白有古意但不文言堆砌，单镜台词不超过 25 字
        - 冲突优先：忠义抉择、军情突变、对峙亮刀、火光夜袭
        - 每集 8-10 个镜头，后 1/3 必须情绪或动作高潮

        ## 视觉风格前缀
        国风史诗动漫电影感，汉末三国，电影级侧光与体积光，尘土与火光氛围，竖屏9:16，无文字无水印

        ## 出图禁令
        - visualPrompt / imagePrompt 必须纯中文画面描述
        - 严禁画面中出现汉字、字母、字幕、标题、水印、UI、旌旗可读字样（旗帜可有模糊色块但不可辨认文字）

        ## 人物锁定写法
        - 每人 imagePrompt 用中文写死：脸型、须眉、发髻、服饰颜色、兵器、标志特征
        - 例：红脸长须关羽，卧蚕眉，绿袍金甲，手提青龙偃月刀
        - characterNames 必须与人物表 name 完全一致；分镜必须引用人物库参考图

        ## 去 AI 味
        - 甲胄有磨损与尘土，战袍有褶皱与溅污，皮肤有风霜感
        - 夜战用火把与月光，避免均匀假光；眼神要有戏
        - 运镜克制：推近、跟移、轻微手持感，避免乱切

        ## 音效
        - 刀剑出鞘、马蹄、鼓角、火把噼啪、甲叶碰撞、夜风、心跳（高潮）

        ## 镜头语言
        - 开场 3 秒：兵器特写或对峙眼神
        - 中段：半身对白 + 环境建立
        - 高潮：动作中景或情绪大特写，时长 8-10 秒

        ## 节奏
        可观看短剧节奏，每镜7-10秒，前3秒钩子，后三分之一高潮

        ## 画幅
        aspect_ratio: 9:16
        """;

    public static string EnsureConstraints(string content)
    {
        var trimmed = content.Trim();
        if (trimmed.Contains("视觉风格", StringComparison.OrdinalIgnoreCase)) return trimmed;
        return trimmed + "\n\n## 视觉风格前缀\n国风动漫电影感，电影布光，竖屏9:16，无文字无水印";
    }

    public static DramaSkillVisualHints ExtractVisualHints(string skillContent)
    {
        var style = ExtractLineValue(skillContent, "visual_style", "视觉风格前缀", "Visual Style");
        var pacing = ExtractLineValue(skillContent, "pacing", "节奏", "Pacing");
        var aspect = ExtractLineValue(skillContent, "aspect_ratio", "画幅", "Aspect Ratio") ?? "9:16";
        return new DramaSkillVisualHints(style, pacing, aspect);
    }

    private static string? ExtractLineValue(string content, params string[] keys)
    {
        foreach (var key in keys)
        {
            var pattern = $@"{Regex.Escape(key)}\s*[:：]\s*(.+)$";
            var match = Regex.Match(content, pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
            if (match.Success)
            {
                var value = match.Groups[1].Value.Trim();
                if (!string.IsNullOrWhiteSpace(value)) return value.TrimEnd('-', ' ');
            }

            var sectionPattern = $@"##\s*{Regex.Escape(key)}\s*\r?\n([^\n#]+)";
            var sectionMatch = Regex.Match(content, sectionPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (sectionMatch.Success)
            {
                var value = sectionMatch.Groups[1].Value.Trim();
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
        }

        return null;
    }
}
