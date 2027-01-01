using EventSourcing.Shared.Models;
using HookModule.Domain;

namespace HookModule.Application.Running;

/// <summary>Fails the delivery, so the broker runs this hook again later.</summary>
public sealed class LuaHookFailedException(LuaHookStateData hook, EventExecutionInfo info, string error)
    : Exception($"Lua hook '{hook.Name}' ({hook.Id.Value}) failed for {info.EventName} "
                + $"{info.AggregateId.Value}:{info.OrderNumber}: {error}");
