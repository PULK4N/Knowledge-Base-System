using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using MemoryModule.API.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace MemoryModule.API.Hooks;

/// <summary>
/// Tells the pages that watch a memory that it changed. Only the memory ID is
/// sent; the page reads the new state itself.
/// </summary>
public sealed class MemoryUpdatedHook(IHubContext<MemoryHub> hub) : IEventHook
{
    public Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
    {
        var memoryId = payload.EventExecutionInfo.AggregateId.Value;

        return hub.Clients
            .Group(MemoryHub.GroupName(memoryId))
            .SendAsync(MemoryHub.UpdatedMethod, memoryId, cancellationToken);
    }
}
