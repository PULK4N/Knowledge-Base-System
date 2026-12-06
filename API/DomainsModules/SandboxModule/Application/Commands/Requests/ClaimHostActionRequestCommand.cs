using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using SandboxModule.Application.DTOs;
using SandboxModule.Domain;
using SandboxModule.Domain.Events;
using SharedModule.Constants;

namespace SandboxModule.Application.Commands;

/// <summary>Takes a request for this runner. A request already claimed fails validation.</summary>
public sealed class ClaimHostActionRequestCommand(
    StateMachineHandler stateMachineHandler
) : RunnerCommand<HostActionRequestDto>
{
    protected override async Task<HostActionRequestDto> ExecuteInternal(Executor executor)
    {
        var state = await stateMachineHandler.ExecuteEvents(EventPayload.Create(
            executor.Id,
            AggregateId.FromDatabaseGuid(RequestId),
            StateMachineIds.SandboxRequest,
            new HostActionClaimedV1(new UserId(executor.Id.Value))
        ));

        return HostActionRequestDto.FromStateData((HostActionRequestStateData)state.StateData);
    }
}
