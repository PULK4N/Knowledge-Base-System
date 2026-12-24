using ProjectModule.Shared;

namespace ProjectModule.Application.Sandboxes;

/// <summary><paramref name="ServerUrl"/> holds <c>{sandboxId}</c>, because each sandbox runs its own server.</summary>
public sealed record SandboxServerOptions(string ServerUrl)
{
    public const string ServerUrlKey = "Sandboxes:ServerUrl";
    public const string DefaultServerUrl = "http://kb-sandbox-{sandboxId}:8700";

    public Uri UrlOf(SandboxId sandboxId, string path) =>
        new(ServerUrl.Replace("{sandboxId}", sandboxId.Value.ToString("D")).TrimEnd('/') + path);
}
