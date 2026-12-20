namespace SandboxModule.Application.DTOs;

public sealed record DelegationResult(Guid TaskId, List<Guid> Children)
{
    public bool Interrupt => true;
    public string Message => "Waiting for delegated work.";
}
