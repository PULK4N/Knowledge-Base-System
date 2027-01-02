using EventSourcing.Shared.Models;

namespace HookModule.Domain;

/// <summary>Lua an administrator wrote for one backend event.</summary>
public sealed class LuaHookStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsCreated { get; set; }
    public bool IsDeleted { get; set; }
    public bool IsEnabled { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>An exact event version, such as AgentTaskCompletedV1, or a family, such as AgentTaskCompleted.</summary>
    public string EventName { get; set; } = string.Empty;

    public string Script { get; set; } = string.Empty;

    /// <summary>JSON text for testing the script; empty until an administrator saves some.</summary>
    public string TestEvent { get; set; } = string.Empty;
    public string TestState { get; set; } = string.Empty;
}
