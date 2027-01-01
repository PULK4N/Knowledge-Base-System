namespace HookModule.Persistence.Models;

/// <summary>One hook without its script, for the list page and for finding the hooks of an event.</summary>
public sealed class LuaHookListEntry
{
    public required Guid HookId { get; set; }
    public required string Name { get; set; }
    public required string EventName { get; set; }
    public bool IsEnabled { get; set; }
    public DateTime UpdatedAt { get; set; }
    public long ProjectedOrderNumber { get; set; }
}
