namespace ProjectModule.Shared;

public interface ISandboxSessionValidator
{
    Task<bool> IsCurrent(SandboxSession session, Guid accountId);
}
