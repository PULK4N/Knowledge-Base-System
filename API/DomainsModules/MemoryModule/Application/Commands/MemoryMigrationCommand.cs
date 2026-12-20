using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Application.Models;
using MemoryModule.Domain;

namespace MemoryModule.Application.Commands;

/// <summary>
/// Pages through every session in stable memory ID order and lets the subclass migrate each one.
/// A failure in one memory is reported and the rest of the page goes on.
/// </summary>
public abstract class MemoryMigrationCommand(StateMachineHandler handler) : Command<SandboxMigrationResult>
{
    protected StateMachineHandler Handler { get; } = handler;

    public int BatchSize { get; set; }
    public Guid? Cursor { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) => Task.FromResult(BatchSize is > 0 and <= 500);

    protected override async Task<SandboxMigrationResult> ExecuteInternal(Executor executor)
    {
        var result = new SandboxMigrationResult();
        if ((await Handler.GetByAggregateId(MemoryAggregateIds.SessionAggregateMap))?.StateData
            is not SessionAggregateMapStateData map)
            return result;

        var batch = map.AggregateIdsBySession.Values
            .Where(id => Cursor is null || id.Value.CompareTo(Cursor.Value) > 0)
            .Distinct()
            .OrderBy(id => id.Value)
            .Take(BatchSize + 1)
            .ToList();
        if (batch.Count > BatchSize)
            result.NextCursor = batch[BatchSize - 1].Value;

        foreach (var id in batch.Take(BatchSize))
        {
            result.Scanned++;
            try
            {
                await Migrate(id, executor, result);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                result.Failed++;
                result.Issues[id.Value] = $"Migration failed ({error.GetType().Name}).";
            }
        }

        return result;
    }

    protected abstract Task Migrate(AggregateId id, Executor executor, SandboxMigrationResult result);
}
