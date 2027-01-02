using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Domain.Events;

namespace HookModule.Application.Commands;

/// <summary>Keeps the event and state JSON to test a hook with. Running a test never does this by itself.</summary>
public sealed class SaveLuaHookTestDataCommand(LuaHooks hooks) : Command<LuaHookDto>
{
    public Guid Id { get; set; }
    public string TestEvent { get; set; } = string.Empty;
    public string TestState { get; set; } = string.Empty;

    public override Task<bool> IsAuthorized(Executor executor) => LuaHooks.CanManage(executor);

    protected override async Task<LuaHookDto> ExecuteInternal(Executor executor)
    {
        await hooks.Get(Id);
        CheckJson("event", TestEvent);
        CheckJson("state", TestState);
        return await hooks.Save(
            executor, AggregateId.FromDatabaseGuid(Id), new LuaHookTestDataSavedV1(TestEvent, TestState));
    }

    private static void CheckJson(string name, string json)
    {
        try
        {
            using var _ = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"The test {name} is not valid JSON.");
        }
    }
}
