namespace AgentTaskModule.Application.DTOs;

/// <summary><see cref="Interrupt"/> tells the Codex plugin to stop the caller's turn until results arrive.</summary>
public sealed record DelegationResult(List<Guid> TaskIds)
{
    public bool Interrupt => true;
    public string Message => "Waiting for delegated work.";
}
