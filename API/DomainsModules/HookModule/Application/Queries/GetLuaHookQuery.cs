using ActionModule.Shared;
using ActionModule.Shared.Models;
using HookModule.Application.DTOs;

namespace HookModule.Application.Queries;

public sealed class GetLuaHookQuery(LuaHooks hooks) : Query<LuaHookDto>
{
    public Guid Id { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => LuaHooks.CanManage(executor);

    protected override Task<LuaHookDto> ExecuteInternal(Executor executor) => hooks.Get(Id);
}
