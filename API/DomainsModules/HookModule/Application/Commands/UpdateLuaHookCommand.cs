using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Domain.Events;

namespace HookModule.Application.Commands;

public sealed class UpdateLuaHookCommand(LuaHooks hooks) : Command<LuaHookDto>
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string EventName { get; set; } = string.Empty;
    public string Script { get; set; } = string.Empty;

    public override Task<bool> IsAuthorized(Executor executor) => LuaHooks.CanManage(executor);

    protected override async Task<LuaHookDto> ExecuteInternal(Executor executor)
    {
        await hooks.Get(Id);
        hooks.CheckDefinition(EventName, Script);
        return await hooks.Save(
            executor, AggregateId.FromDatabaseGuid(Id), new LuaHookEditedV1(Name.Trim(), EventName, Script));
    }
}
