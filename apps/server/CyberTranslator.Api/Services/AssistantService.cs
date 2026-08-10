using CyberTranslator.Core.Llm;
using CyberTranslator.Infrastructure.Abstractions;
using System.Text;
using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Api.Services;

public interface IAssistantService
{
    IAsyncEnumerable<string> StreamReplyAsync(
        Guid userId,
        Guid sessionId,
        string userContent,
        CancellationToken ct);
}

public sealed class AssistantService : IAssistantService
{
    private const int MaxHistoryMessages = 20;

    private readonly IAssistantStore _store;
    private readonly ModelRouter _router;

    public AssistantService(IAssistantStore store, ModelRouter router)
    {
        _store = store;
        _router = router;
    }

    public async IAsyncEnumerable<string> StreamReplyAsync(
        Guid userId,
        Guid sessionId,
        string userContent,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var content = userContent.Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("消息不能为空。");
        }

        var session = await _store.GetSessionAsync(userId, sessionId, ct)
            ?? throw new InvalidOperationException("会话不存在。");

        var history = await _store.ListMessagesAsync(sessionId, MaxHistoryMessages, ct);
        await _store.AddMessageAsync(sessionId, "user", content, ct);

        if (history.Count == 0 && session.Title == "新会话")
        {
            session.Title = content.Length > 40 ? content[..40] + "…" : content;
            await _store.UpdateSessionAsync(session, ct);
        }
        else
        {
            session.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateSessionAsync(session, ct);
        }

        var prompt = BuildChatPrompt(history, content);
        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Assistant, ct);
        var fullReply = new StringBuilder();

        await foreach (var chunk in resolved.Client.StreamAsync(
                           prompt,
                           ct,
                           resolved.IsRemote ? null : resolved.ModelName))
        {
            fullReply.Append(chunk);
            yield return chunk;
        }

        var replyText = fullReply.ToString().Trim();
        if (!string.IsNullOrWhiteSpace(replyText))
        {
            await _store.AddMessageAsync(sessionId, "assistant", replyText, ct);
        }
    }

    private static string BuildChatPrompt(IReadOnlyList<AssistantMessageEntity> history, string newUserMessage)
    {
        var sb = new StringBuilder();
        sb.AppendLine("你是 PeaceTalk 全局 AI 助手，帮助用户解答问题、提供建议与说明。");
        sb.AppendLine("回答简洁清晰，优先使用中文。");
        sb.AppendLine();

        foreach (var msg in history)
        {
            var label = msg.Role == "assistant" ? "助手" : "用户";
            sb.AppendLine($"{label}：{msg.Content}");
            sb.AppendLine();
        }

        sb.AppendLine($"用户：{newUserMessage}");
        sb.AppendLine("助手：");
        return sb.ToString();
    }
}
