namespace ProjectModule.Application.HostActions;

/// <summary>What a host action's Lua <c>build</c> function receives as <c>ctx</c>.</summary>
public sealed record HostActionContext(
    string Os,
    string RepoPath,
    Guid ProjectId,
    Guid AgentId,
    Guid SessionId,
    Guid ActionId,
    string ActionName
)
{
    /// <summary>Windows when the repository path starts with a drive letter or a UNC prefix.</summary>
    public static string OsFromPath(string repositoryPath) =>
        repositoryPath.Length >= 2 && repositoryPath[1] == ':' || repositoryPath.StartsWith(@"\\")
            ? "windows"
            : "linux";
}
