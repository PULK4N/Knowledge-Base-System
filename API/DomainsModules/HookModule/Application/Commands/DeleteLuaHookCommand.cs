using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Domain.Events;

namespace HookModule.Application.Commands;

/// <summary>Returns the hook as it was last saved.</summary>
public sealed class DeleteLuaHookCommand(LuaHooks hooks) : Command<LuaHookDto>
{
    public Guid Id { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => LuaHooks.CanManage(executor);

    protected override async Task<LuaHookDto> ExecuteInternal(Executor executor)
    {
        await hooks.Get(Id);
        return await hooks.Save(executor, AggregateId.FromDatabaseGuid(Id), new LuaHookDeletedV1());
    }
}
