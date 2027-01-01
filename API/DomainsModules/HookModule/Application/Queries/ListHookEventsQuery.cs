using ActionModule.Shared;
using ActionModule.Shared.Models;
using HookModule.Application.DTOs;

namespace HookModule.Application.Queries;

public sealed class ListHookEventsQuery(EventCatalog events) : Query<List<HookEventDto>>
{
    public override Task<bool> IsAuthorized(Executor executor) => LuaHooks.CanManage(executor);

    protected override Task<List<HookEventDto>> ExecuteInternal(Executor executor) => Task.FromResult(events.Events);
}
