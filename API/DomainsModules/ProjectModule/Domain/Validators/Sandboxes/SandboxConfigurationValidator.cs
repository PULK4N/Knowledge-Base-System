using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class SandboxConfigurationValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var project = (ProjectStateData)stateData;
        var configured = project.SandboxConfiguration is not null;
        var reason = payload.EventData switch
        {
            SandboxCoordinatorSetV1 created when created.CoordinatorAgentId.Value == Guid.Empty =>
                "Choose a coordinator.",
            SandboxCoordinatorSetV1 => null,
            _ when !configured => "Configure the project's coordinator first.",
            SandboxAddedV2 added when added.AgentCli != AgentCli.Codex => "Only Codex is supported.",
            SandboxUpdatedV2 updated when updated.AgentCli != AgentCli.Codex => "Only Codex is supported.",
            _ => null
        };
        return EventValidationResult.FromPayload(payload, nameof(SandboxConfigurationValidator), reason is null, reason);
    }
}
