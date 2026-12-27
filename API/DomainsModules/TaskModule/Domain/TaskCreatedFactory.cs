using TaskModule.Domain.Events;
using TaskModule.Shared;
using IdentityModule.Shared;
using ProjectModule.Shared;

namespace TaskModule.Domain;

public static class TaskCreatedFactory
{
    public static TaskCreatedV1 ForChat(
        TaskId rootId,
        SandboxId sandboxId,
        UserId agentId,
        Guid threadId
    ) =>
        new(
            [
                new TaskStepDefinition([new AgentTaskDefinition(rootId, sandboxId, agentId, null, threadId)], [])
            ]
        );
}
