using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Domain.Models;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Events;

public interface IHostActionAdded : IEvent;

public readonly record struct HostActionAddedV1(
    HostActionId ActionId,
    string Name,
    string Description,
    string ArgsSchema,
    string LuaScript,
    ProjectPermissionId PermissionId,
    ActionWeight Weight,
    TimeSpan Timeout,
    bool AutoCompact,
    string ToolResponse,
    string ResultMessage
) : IHostActionAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.HostActions[ActionId] = new HostAction
        {
            Id = ActionId,
            Name = Name,
            Description = Description,
            ArgsSchema = ArgsSchema,
            LuaScript = LuaScript,
            PermissionId = PermissionId,
            Weight = Weight,
            Timeout = Timeout,
            AutoCompact = AutoCompact,
            ToolResponse = ToolResponse,
            ResultMessage = ResultMessage
        };
        return project;
    }
}

public readonly record struct HostActionAddedV2(
    HostActionId ActionId,
    string Name,
    string Description,
    string ArgsSchema,
    string LuaScript,
    ProjectPermissionId PermissionId,
    ActionWeight Weight,
    TimeSpan Timeout,
    bool AutoCompact,
    bool Interrupt,
    string ToolResponse,
    string ResultMessage
) : IHostActionAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.HostActions[ActionId] = new HostAction
        {
            Id = ActionId,
            Name = Name,
            Description = Description,
            ArgsSchema = ArgsSchema,
            LuaScript = LuaScript,
            PermissionId = PermissionId,
            Weight = Weight,
            Timeout = Timeout,
            AutoCompact = AutoCompact,
            Interrupt = Interrupt,
            ToolResponse = ToolResponse,
            ResultMessage = ResultMessage
        };
        return project;
    }
}
