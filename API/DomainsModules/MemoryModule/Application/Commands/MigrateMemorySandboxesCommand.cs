using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Application.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using ProjectModule.Domain;
using ProjectModule.Persistence.Interfaces;
using ProjectModule.Shared;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Commands;

/// <summary>
/// Assigns historical memories the sandbox named in their hook payloads, together with the project
/// that holds it. Those payloads carry no project, so the projects are read once per request.
/// </summary>
public sealed class MigrateMemorySandboxesCommand(
    StateMachineHandler handler,
    IPolicyProjectSummaryRepository projectSummaries
) : Command<SandboxMigrationResult>
{
    private Dictionary<SandboxId, ProjectId>? _projectsBySandbox;

    public int BatchSize { get; set; }
    public Guid? Cursor { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) => Task.FromResult(BatchSize is > 0 and <= 500);

    protected override async Task<SandboxMigrationResult> ExecuteInternal(Executor executor)
    {
        var result = new SandboxMigrationResult();
        if ((await handler.GetByAggregateId(MemoryAggregateIds.SessionAggregateMap))?.StateData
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

    private async Task Migrate(AggregateId id, Executor executor, SandboxMigrationResult result)
    {
        if ((await handler.GetByAggregateId(id))?.StateData is not MemoryStateData { IsDeleted: false } memory)
        {
            result.Skipped++;
            result.Issues[id.Value] = "Memory missing or deleted.";
            return;
        }
        if (memory.SandboxId is not null)
        {
            result.AlreadySet++;
            return;
        }

        var (sandbox, issue) = HistoricalSandbox(memory);
        if (sandbox is null)
        {
            result.Skipped++;
            result.Issues[id.Value] = issue!;
            return;
        }

        if (!(await ProjectsBySandbox()).TryGetValue(sandbox.Value, out var project))
        {
            result.Skipped++;
            result.Issues[id.Value] = "No project holds the sandbox.";
            return;
        }

        try
        {
            await handler.ExecuteEvents(EventPayload.Create(executor.Id, id, StateMachineIds.Memory,
                new MemorySandboxAssignedV1(project, sandbox.Value)));
            result.Assigned++;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // A competing batch may have assigned this memory between the read and the write.
            if ((await handler.GetByAggregateId(id))?.StateData is not MemoryStateData { SandboxId: not null })
                throw;
            result.AlreadySet++;
        }
    }

    /// <summary>Read on the first memory that needs it, then reused for the rest of the run.</summary>
    private async Task<Dictionary<SandboxId, ProjectId>> ProjectsBySandbox()
    {
        if (_projectsBySandbox is not null)
            return _projectsBySandbox;

        _projectsBySandbox = [];
        foreach (var summary in await projectSummaries.List())
        {
            if ((await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(summary.ProjectId)))?.StateData
                is not ProjectStateData { IsDeleted: false } project)
                continue;
            foreach (var sandboxId in project.Sandboxes.Keys)
                _projectsBySandbox[sandboxId] = new ProjectId(summary.ProjectId);
        }

        return _projectsBySandbox;
    }

    private static (SandboxId? Id, string? Issue) HistoricalSandbox(MemoryStateData memory)
    {
        SandboxId? found = null;
        foreach (var hook in memory.ChatPrompts.Values.SelectMany(prompt => prompt.PromptHookRecords))
        {
            if (hook.Payload.ValueKind != JsonValueKind.Object
                || !hook.Payload.TryGetProperty("kb_sandbox_id", out var value)
                || value.ValueKind == JsonValueKind.Null)
                continue;
            if (value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString()))
                continue;
            if (value.ValueKind != JsonValueKind.String
                || !Guid.TryParse(value.GetString(), out var id) || id == Guid.Empty)
                return (null, "Invalid sandbox ID.");
            if (found is { } previous && previous.Value != id)
                return (null, "Conflicting sandbox IDs.");
            found = new SandboxId(id);
        }
        return found is null ? (null, "No sandbox ID.") : (found, null);
    }
}
