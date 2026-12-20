using System.Text.Json;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using ProjectModule.Domain;
using ProjectModule.Shared;
using SharedModule.Constants;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Commands;

/// <summary>
/// Gives a session outside a sandbox the project of the folder its hooks run in. The map is read
/// before the write because the event callback only returns a list; the callback decides from the
/// memory's state whether the project is still missing.
/// </summary>
internal static class MemoryProjectAssignment
{
    /// <summary>Null for sandbox sessions, whose project comes with their sandbox, and for unmapped folders.</summary>
    public static async Task<ProjectId?> FromFolder(
        StateMachineHandler stateMachineHandler, Executor executor, JsonElement payload)
    {
        if (executor.SandboxSession is not null
            || payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("cwd", out var cwd)
            || cwd.ValueKind != JsonValueKind.String)
            return null;

        var map = (await stateMachineHandler.GetByAggregateId(
                AggregateId.FromDatabaseGuid(StateDataAggregateIds.RepositoryToProjectMap)))?.StateData
            as RepositoryToProjectMapStateData;

        return map is not null && RepositoryPathMatch.Longest(map.RepositoryToProjectMap, cwd.GetString()!) is { } id
            ? new ProjectId(id.Value)
            : null;
    }

    /// <summary>For an existing memory: the callback state already includes the hook event.</summary>
    public static List<EventPayload> IfMissing(
        Executor executor, StateInfo memoryState, ProjectId? project, List<EventPayload> events)
    {
        var memory = (MemoryStateData)memoryState.StateData;
        return project is { } id && memory.ProjectId is null
            ? [.. events, Assignment(executor, memory.Id, id)]
            : events;
    }

    /// <summary>For a new memory, which has no project yet.</summary>
    public static List<EventPayload> OnCreation(
        Executor executor, AggregateId memoryId, ProjectId? project, List<EventPayload> events) =>
        project is { } id ? [.. events, Assignment(executor, memoryId, id)] : events;

    private static EventPayload Assignment(Executor executor, AggregateId memoryId, ProjectId project) =>
        EventPayload.Create(executor.Id, memoryId, StateMachineIds.Memory, new MemoryProjectAssignedV1(project));
}
