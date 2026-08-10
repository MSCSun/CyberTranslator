using CyberTranslator.Api.Hubs;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Models;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Services;

public sealed class KnowledgeHubProgressNotifier : IKnowledgeProgressNotifier
{
    private readonly IHubContext<KnowledgeHub> _hub;

    public KnowledgeHubProgressNotifier(IHubContext<KnowledgeHub> hub) => _hub = hub;

    public Task NotifyJobProgressAsync(Guid userId, KnowledgeJobSummary job, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobProgress", job, ct);

    public Task NotifyJobCompletedAsync(Guid userId, KnowledgeJobSummary job, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobCompleted", job, ct);

    public Task NotifyJobFailedAsync(Guid userId, Guid jobId, string message, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobFailed", new { jobId, message }, ct);
}
