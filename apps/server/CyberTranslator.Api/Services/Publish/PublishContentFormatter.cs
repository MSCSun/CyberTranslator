using System.Net;
using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Services.Fanqie;

namespace CyberTranslator.Api.Services.Publish;

public static class PublishContentFormatter
{
    public static string ToPlainText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        return text.Replace("\r\n", "\n").Trim();
    }

    public static string ToFanqieHtml(string text) => FanqieContentFormatter.ToChapterHtml(text);

    public static string ToWeChatHtml(string text)
    {
        var paragraphs = ToPlainText(text)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p.Replace("**", string.Empty))
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => $"<p>{WebUtility.HtmlEncode(EnsureIndent(p))}</p>");
        return $"<section>{string.Join(string.Empty, paragraphs)}</section>";
    }

    private static string EnsureIndent(string line)
    {
        if (line.StartsWith('\u3000') || line.StartsWith(' ')) return line;
        return $"\u3000\u3000{line}";
    }
}
