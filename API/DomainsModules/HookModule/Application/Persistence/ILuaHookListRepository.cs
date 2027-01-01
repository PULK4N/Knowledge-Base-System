using HookModule.Application.DTOs;

namespace HookModule.Application.Persistence;

public interface ILuaHookListRepository
{
    /// <summary>Every hook without its script, last changed first and then by name.</summary>
    Task<List<LuaHookListItemDto>> List(CancellationToken cancellationToken);
}
