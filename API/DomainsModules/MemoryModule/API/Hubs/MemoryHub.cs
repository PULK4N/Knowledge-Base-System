using Microsoft.AspNetCore.SignalR;

namespace MemoryModule.API.Hubs;

/// <summary>
/// Lets an open session page listen for changes to one memory. Clients join
/// the memory's group and fetch the memory again when
/// <see cref="UpdatedMethod"/> arrives. Login is enforced by the API's
/// fallback authorization policy, like every controller.
/// </summary>
public sealed class MemoryHub : Hub
{
    public const string Path = "/api/hubs/memories";
    public const string UpdatedMethod = "memoryUpdated";

    public Task Join(Guid memoryId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, GroupName(memoryId));

    public Task Leave(Guid memoryId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(memoryId));

    public static string GroupName(Guid memoryId) => $"memory:{memoryId}";
}
