using ActionModule.Shared.Models;
using EventSourcing.Core;
using PolicyModule.Domain.Events;

namespace PolicyModule.Application.Commands;

public sealed class UpdateDefaultToolsPolicyCommand(StateMachineHandler handler) : PolicyCommand(handler)
{
    public required string Template { get; set; }

    public override async Task<bool> IsAuthorized(Executor executor) =>
        executor.IsAdministrator && await base.IsAuthorized(executor);

    protected override Task<object> ExecuteInternal(Executor executor) =>
        ExecuteGeneralPoliciesEvent(executor, new DefaultToolsPolicyUpdatedV1(Template));
}
