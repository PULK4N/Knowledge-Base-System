using System.Text.Json;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Application.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using ProjectModule.Domain;
using ProjectModule.Shared;
using SharedModule.Constants;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Commands;

/// <summary>
/// Gives sessions without a project the project of the first recorded <c>cwd</c> that lies in a
/// mapped repository, matched by the longest mapped path, as the live hooks do when they record it.
/// Run it after the sandbox migration, so sandbox sessions get their sandbox and project together.
/// </summary>
public sealed class MigrateMemoryProjectsCommand(StateMachineHandler handler) : MemoryMigrationCommand(handler)
{
    private RepositoryToProjectMapStateData? _map;

    protected override async Task Migrate(AggregateId id, Executor executor, SandboxMigrationResult result)
    {
        if ((await Handler.GetByAggregateId(id))?.StateData is not MemoryStateData { IsDeleted: false } memory)
        {
            result.Skipped++;
            result.Issues[id.Value] = "Memory missing or deleted.";
            return;
        }
        if (memory.ProjectId is not null)
        {
            result.AlreadySet++;
            return;
        }

        var map = await RepositoryMap();
        var project = map is null
            ? null
            : Folders(memory)
                .Select(folder => RepositoryPathMatch.Longest(map.RepositoryToProjectMap, folder))
                .FirstOrDefault(match => match is not null);
        if (project is null)
        {
            result.Skipped++;
            result.Issues[id.Value] = "No mapped path.";
            return;
        }

        try
        {
            await Handler.ExecuteEvents(EventPayload.Create(executor.Id, id, StateMachineIds.Memory,
                new MemoryProjectAssignedV1(new ProjectId(project.Value.Value))));
            result.Assigned++;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // A hook may have assigned the project between the read and the write.
            if ((await Handler.GetByAggregateId(id))?.StateData is not MemoryStateData { ProjectId: not null })
                throw;
            result.AlreadySet++;
        }
    }

    /// <summary>Read on the first memory that needs it, then reused for the rest of the request.</summary>
    private async Task<RepositoryToProjectMapStateData?> RepositoryMap() =>
        _map ??= (await Handler.GetByAggregateId(
                AggregateId.FromDatabaseGuid(StateDataAggregateIds.RepositoryToProjectMap)))?.StateData
            as RepositoryToProjectMapStateData;

    /// <summary>The recorded folders in the order the hooks ran: by prompt, its prompt hooks before its tool calls.</summary>
    private static IEnumerable<string> Folders(MemoryStateData memory) =>
        memory.ChatPrompts.Values
            .OrderBy(prompt => prompt.PromptStartTimestamp)
            .SelectMany(prompt => prompt.PromptHookRecords.Select(hook => hook.Payload)
                .Concat(prompt.ToolCalls.Select(call => call.Payload)))
            .Select(payload => payload.ValueKind == JsonValueKind.Object
                && payload.TryGetProperty("cwd", out var cwd)
                && cwd.ValueKind == JsonValueKind.String
                    ? cwd.GetString()
                    : null)
            .OfType<string>();
}
