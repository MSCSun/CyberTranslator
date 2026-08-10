using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>
/// Incrementally splits LLM tokens into thinking vs answer by detecting
/// <c>&lt;think&gt;</c> / <c>&lt;thinking&gt;</c> wrappers without waiting for the full completion.
/// </summary>
internal sealed class ThinkTagStreamParser
{
    private static readonly string[] OpenTags = ["<thinking>", "<think>"];
    private static readonly string[] CloseTags = ["</thinking>", "</think>"];

    private readonly StringBuilder _pending = new();
    private bool _inThinking;

    public IEnumerable<(string Type, string Text)> Feed(string chunk)
    {
        if (string.IsNullOrEmpty(chunk)) yield break;
        _pending.Append(chunk);

        while (true)
        {
            var s = _pending.ToString();
            if (_inThinking)
            {
                var close = FindEarliestTag(s, CloseTags, out var tagLen);
                if (close < 0)
                {
                    var emitLen = SafePrefixLength(s, CloseTags);
                    if (emitLen <= 0) yield break;
                    var text = s[..emitLen];
                    _pending.Remove(0, emitLen);
                    if (text.Length > 0)
                        yield return ("thinking", text);
                    continue;
                }

                if (close > 0)
                    yield return ("thinking", s[..close]);

                _pending.Remove(0, close + tagLen);
                _inThinking = false;
                continue;
            }

            var open = FindEarliestTag(s, OpenTags, out var openLen);
            if (open < 0)
            {
                var emitLen = SafePrefixLength(s, OpenTags);
                if (emitLen <= 0) yield break;
                var text = s[..emitLen];
                _pending.Remove(0, emitLen);
                if (text.Length > 0)
                    yield return ("token", text);
                continue;
            }

            if (open > 0)
                yield return ("token", s[..open]);

            _pending.Remove(0, open + openLen);
            _inThinking = true;
        }
    }

    public IEnumerable<(string Type, string Text)> Flush()
    {
        if (_pending.Length == 0) yield break;
        var text = _pending.ToString();
        _pending.Clear();
        if (string.IsNullOrEmpty(text)) yield break;
        yield return (_inThinking ? "thinking" : "token", text);
        _inThinking = false;
    }

    /// <summary>
    /// Prefer longer tags first so <c>&lt;think&gt;</c> does not match inside <c>&lt;thinking&gt;</c>.
    /// </summary>
    private static int FindEarliestTag(string s, string[] tags, out int tagLen)
    {
        var bestIdx = -1;
        tagLen = 0;
        foreach (var tag in tags)
        {
            var idx = s.IndexOf(tag, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) continue;
            if (bestIdx < 0 || idx < bestIdx || (idx == bestIdx && tag.Length > tagLen))
            {
                bestIdx = idx;
                tagLen = tag.Length;
            }
        }

        return bestIdx;
    }

    /// <summary>
    /// Hold back a trailing suffix that might be an incomplete tag.
    /// </summary>
    private static int SafePrefixLength(string s, string[] tags)
    {
        if (s.Length == 0) return 0;
        var maxHold = tags.Max(t => t.Length) - 1;
        if (maxHold <= 0) return s.Length;

        for (var i = Math.Max(0, s.Length - maxHold); i < s.Length; i++)
        {
            var suffix = s[i..];
            if (tags.Any(t => t.StartsWith(suffix, StringComparison.OrdinalIgnoreCase)))
                return i;
        }

        return s.Length;
    }
}
