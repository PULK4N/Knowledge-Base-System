using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using HookModule.Domain;

namespace HookModule.Persistence;

public sealed class LuaHookListProjector(LuaHookListRepository repository) : IProjector
{
    public async Task Update(List<StateInfo> stateInfos)
    {
        foreach (var stateInfo in stateInfos)
            if (stateInfo.StateData is LuaHookStateData hook)
                await repository.Write(hook, stateInfo.CurrentOrderNumber, stateInfo.LastUpdateTimestamp);
    }
}
