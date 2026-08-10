namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeProgressNotifier
{
    Task NotifyJobProgressAsync(Guid userId, KnowledgeJobSummary job, CancellationToken ct);
    Task NotifyJobCompletedAsync(Guid userId, KnowledgeJobSummary job, CancellationToken ct);
    Task NotifyJobFailedAsync(Guid userId, Guid jobId, string message, CancellationToken ct);
}
