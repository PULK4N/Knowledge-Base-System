using ActionModule.Shared;
using ActionModule.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Application.Persistence;

namespace HookModule.Application.Queries;

public sealed class ListLuaHooksQuery(ILuaHookListRepository list) : Query<List<LuaHookListItemDto>>
{
    public override Task<bool> IsAuthorized(Executor executor) => LuaHooks.CanManage(executor);

    protected override Task<List<LuaHookListItemDto>> ExecuteInternal(Executor executor) =>
        list.List(CancellationToken.None);
}
