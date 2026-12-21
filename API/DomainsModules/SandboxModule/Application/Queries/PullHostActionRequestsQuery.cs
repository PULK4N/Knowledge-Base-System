using ProjectModule.Shared;
using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Consuming;

namespace SandboxModule.Application.Queries;

/// <summary>
/// Takes at most one queued run from each repository folder the runner names; the runner names only folders
/// that are idle. A run is acknowledged as it is handed out, because it can last longer than a delivery may
/// stay unacknowledged.
/// </summary>
public sealed class PullHostActionRequestsQuery(IPullQueue queue) : Query<List<HostActionRequestDto>>
{
    public List<string> RepositoryPaths { get; set; } = [];

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    protected override async Task<List<HostActionRequestDto>> ExecuteInternal(Executor executor)
    {
        var requests = new List<HostActionRequestDto>();
        foreach (var path in RepositoryPaths.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct())
        {
            var name = HostActionQueue.ForRepository(path);
            var pulled = await queue.Pull(name, TimeSpan.Zero, CancellationToken.None);
            if (pulled is null)
                continue;
            await queue.Acknowledge(name, pulled.DeliveryId, CancellationToken.None);
            requests.Add(JsonSerializer.Deserialize<HostActionRequestDto>(pulled.Body, AgentQueueJson.Options)
                ?? throw new InvalidOperationException("The host action queue holds an empty message."));
        }
        return requests;
    }
}
