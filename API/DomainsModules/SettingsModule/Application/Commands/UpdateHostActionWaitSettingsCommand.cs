using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using SettingsModule.Application.DTOs;
using SettingsModule.Domain.Events;
using SharedModule.Constants;

namespace SettingsModule.Application.Commands;

public sealed class UpdateHostActionWaitSettingsCommand(StateMachineHandler handler)
    : Command<HostActionWaitSettingsDto>
{
    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    public int DefaultWaitMinutes { get; set; }

    protected override async Task<HostActionWaitSettingsDto> ExecuteInternal(Executor executor)
    {
        await handler.ExecuteEvents(EventPayload.Create(executor.Id,
            AggregateId.FromDatabaseGuid(StateDataAggregateIds.Settings), StateMachineIds.Settings,
            new HostActionWaitSettingsUpdatedV1(DefaultWaitMinutes)));
        return new(DefaultWaitMinutes);
    }
}
