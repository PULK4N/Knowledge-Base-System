using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Application.Models;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace ProjectModule.Application.Commands;

public sealed class AddProjectPermissionCommand(
    StateMachineHandler stateMachineHandler
) : ProjectPermissionCommand(stateMachineHandler)
{
    public string Key { get; set; } = string.Empty;

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        var permissionId = new ProjectPermissionId(DatabaseFriendlyGuidGenerator.NewGuid());

        await ExecuteEvents([
            CreatePayload(
                executor,
                AggregateId.FromDatabaseGuid(ProjectId),
                StateMachineIds.Project,
                new ProjectPermissionAddedV1(permissionId, Key.Trim())
            )
        ]);

        return new ProjectPermissionAddedCommandResult(permissionId.Value);
    }
}
