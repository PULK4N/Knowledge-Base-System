using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Domain.Events;

namespace HookModule.Application.Commands;

public sealed class CreateLuaHookCommand(LuaHooks hooks) : Command<LuaHookDto>
{
    public string Name { get; set; } = string.Empty;
    public string EventName { get; set; } = string.Empty;
    public string Script { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => LuaHooks.CanManage(executor);

    protected override Task<LuaHookDto> ExecuteInternal(Executor executor)
    {
        hooks.CheckDefinition(EventName, Script);
        return hooks.Save(executor, AggregateId.New(), new LuaHookCreatedV1(Name.Trim(), EventName, Script, IsEnabled));
    }
}
