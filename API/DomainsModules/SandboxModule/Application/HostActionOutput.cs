namespace SandboxModule.Application;

/// <summary>
/// Where a run writes its files: <c>.sandbox/&lt;actionName&gt;_&lt;requestId&gt;/</c> in the repository. The
/// runner writes it on the host; the agent reads it under <c>/workspace</c>, where the repository is
/// mounted in its container.
/// </summary>
public static class HostActionOutput
{
    public const string ContainerRepositoryPath = "/workspace";

    public static string FolderName(string actionName, Guid requestId) => $"{actionName}_{requestId:D}";

    public static string ContainerDir(string actionName, Guid requestId) =>
        $"{ContainerRepositoryPath}/.sandbox/{FolderName(actionName, requestId)}/";
}
