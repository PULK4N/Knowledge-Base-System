namespace ProjectModule.Application.HostActions;

/// <summary>The script a host action produced, or why the request was turned down.</summary>
public sealed record HostActionBuild(string? Shell, string? Script, string? RejectionReason)
{
    public bool IsAccepted => RejectionReason is null;

    public static HostActionBuild Rejected(string reason) => new(null, null, reason);
}
