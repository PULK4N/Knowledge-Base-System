using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using SharedModule.Constants;

namespace MemoryModule.Application.Commands;

internal static class CodexMemoryCreation
{
    /// <summary>Only the first hook's session-map batch may establish live ownership.</summary>
    public static List<EventPayload> WithSandbox(
        Executor executor, AggregateId memoryId, List<EventPayload> initialEvents)
    {
        if (executor.SandboxSession is { } session)
            initialEvents.Add(EventPayload.Create(executor.Id, memoryId, StateMachineIds.Memory,
                new MemorySandboxAssignedV1(session.ProjectId, session.SandboxId)));

        return initialEvents;
    }
}
