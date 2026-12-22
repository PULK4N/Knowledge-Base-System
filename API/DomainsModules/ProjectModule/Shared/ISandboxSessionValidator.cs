namespace ProjectModule.Shared;

public interface ISandboxSessionValidator
{
    Task<bool> HasSandbox(SandboxSession session);
    Task<bool> IsCurrent(SandboxSession session, Guid accountId);
}
