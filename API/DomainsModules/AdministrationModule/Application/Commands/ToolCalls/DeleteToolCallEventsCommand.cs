using ActionModule.Shared;
using ActionModule.Shared.Models;
using AdministrationModule.Application.DTOs.ToolCalls;
using AdministrationModule.Application.Persistence.ToolCalls;
using Microsoft.Extensions.Caching.Memory;

namespace AdministrationModule.Application.Commands.ToolCalls;

/// <summary>
/// Deletes the tool call events before <see cref="Before"/> with their read model rows and every sent
/// outbox row, then clears the whole in-memory cache (cached events, state and projection checkpoints)
/// so nothing still holds the deleted events, and finally gives the freed space back to the disk.
/// </summary>
public sealed class DeleteToolCallEventsCommand(
    IToolCallCleanupRepository repository,
    IMemoryCache memoryCache
) : Command<ToolCallCleanupResult>
{
    public DateTime Before { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    // Clearing must be possible, otherwise the cache would keep serving the deleted events.
    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(memoryCache is MemoryCache);

    protected override async Task<ToolCallCleanupResult> ExecuteInternal(
        Executor executor
    )
    {
        var counts = await repository.Delete(Before, CancellationToken.None);
        ((MemoryCache)memoryCache).Clear();
        var freedBytes = await repository.Compact(CancellationToken.None);

        return new ToolCallCleanupResult(
            counts.DeletedEvents,
            counts.DeletedToolCallEntries,
            counts.DeletedOutboxRows,
            freedBytes
        );
    }
}
