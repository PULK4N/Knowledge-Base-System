using ActionModule.Shared.Models;
using EventSourcing.Core;
using ProjectModule.Application.HostActions;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

/// <summary>The fields of a host action, shared by adding and updating one.</summary>
public abstract class HostActionDefinitionCommand(
    StateMachineHandler stateMachineHandler
) : SandboxConfigurationCommand(stateMachineHandler)
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(30);

    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ArgsSchema { get; set; } = "{\"type\":\"object\"}";
    public string LuaScript { get; set; } = string.Empty;
    public Guid PermissionId { get; set; }
    public ActionWeight Weight { get; set; }
    public int TimeoutMinutes { get; set; }
    public int TimeoutSeconds { get; set; }
    public bool AutoCompact { get; set; }
    public bool Interrupt { get; set; }
    public string ToolResponse { get; set; } = string.Empty;
    public string ResultMessage { get; set; } = string.Empty;

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && PermissionId != Guid.Empty);

    protected TimeSpan Timeout =>
        TimeoutMinutes == 0 && TimeoutSeconds == 0
            ? DefaultTimeout
            : TimeSpan.FromMinutes(TimeoutMinutes) + TimeSpan.FromSeconds(TimeoutSeconds);

    /// <summary>Rejects a schema that does not parse or a script without <c>build</c>, with the reason.</summary>
    protected void EnsureValidDefinition()
    {
        var problem = HostActionScriptEngine.CheckDefinition(ArgsSchema, LuaScript);
        if (problem is not null)
            throw new InvalidOperationException(problem);
    }
}
