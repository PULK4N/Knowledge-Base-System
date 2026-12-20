using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Domain;
using ProjectModule.Domain.Events;
using ProjectModule.Persistence.Interfaces;
using SharedModule.Constants;

namespace ProjectModule.Application.Commands;

/// <summary>One-time upgrade for pre-coordinator projects. Each stream validates the reset again at write time.</summary>
public sealed class ResetLegacySandboxesCommand(
    IPolicyProjectSummaryRepository projects, StateMachineHandler handler) : Command<int>
{
    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    protected override async Task<int> ExecuteInternal(Executor executor)
    {
        var reset = 0;
        foreach (var project in await projects.List())
        {
            var id = AggregateId.FromDatabaseGuid(project.ProjectId);
            if ((await handler.GetByAggregateId(id))?.StateData is not ProjectStateData
                { IsDeleted: false, SandboxConfiguration: null } state ||
                (!state.AutoCreateSandboxes && state.Sandboxes.Count == 0))
                continue;

            await handler.ExecuteEvents(EventPayload.Create(executor.Id, id,
                StateMachineIds.Project, new LegacySandboxesResetV1()));
            reset++;
        }
        return reset;
    }
}
