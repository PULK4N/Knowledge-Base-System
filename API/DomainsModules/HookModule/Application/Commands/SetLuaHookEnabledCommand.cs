using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Domain.Events;

namespace HookModule.Application.Commands;

public sealed class SetLuaHookEnabledCommand(LuaHooks hooks) : Command<LuaHookDto>
{
    public Guid Id { get; set; }
    public bool IsEnabled { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => LuaHooks.CanManage(executor);

    protected override async Task<LuaHookDto> ExecuteInternal(Executor executor)
    {
        await hooks.Get(Id);
        return await hooks.Save(executor, AggregateId.FromDatabaseGuid(Id),
            IsEnabled ? new LuaHookEnabledV1() : new LuaHookDisabledV1());
    }
}
