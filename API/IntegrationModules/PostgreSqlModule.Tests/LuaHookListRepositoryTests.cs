using EventSourcing.Shared.Models;
using HookModule.Domain;
using HookModule.Persistence;
using Microsoft.EntityFrameworkCore;
using SharedModule.Constants;
using Xunit;

namespace PostgreSqlModule.Tests;

public sealed class LuaHookListRepositoryTests
{
    private static readonly DateTime Now = new(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc);

    /// <summary>Uses the migrations, so it also checks that they create the table the model uses.</summary>
    [PostgreSqlFact]
    public async Task The_list_holds_the_latest_state_of_every_hook_that_is_not_deleted()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await using var context = database.CreateDbContext();
        await context.Database.EnsureDeletedAsync();
        await context.Database.MigrateAsync();
        var repository = new LuaHookListRepository(context);
        var projector = new LuaHookListProjector(repository);
        var slack = Guid.NewGuid();
        var discord = Guid.NewGuid();

        await projector.Update([State(slack, "Slack", 1, 0), State(discord, "Discord", 1, 1)]);
        await projector.Update([State(slack, "Slack renamed", 3, 2)]);
        await projector.Update([State(slack, "Slack", 2, 1)]);

        var hooks = await repository.List(CancellationToken.None);
        Assert.Equal(["Slack renamed", "Discord"], hooks.Select(hook => hook.Name));
        Assert.Equal(("AgentTaskCompleted", true), (hooks[0].EventName, hooks[0].IsEnabled));

        await projector.Update([State(slack, "Slack renamed", 4, 3, isDeleted: true)]);
        await projector.Update([State(slack, "Slack renamed", 4, 3, isDeleted: true)]);
        Assert.Equal("Discord", Assert.Single(await repository.List(CancellationToken.None)).Name);
    }

    private static StateInfo State(Guid id, string name, uint orderNumber, int minutes, bool isDeleted = false)
    {
        var hookId = AggregateId.FromDatabaseGuid(id);
        var state = StateInfo.Create(
            new LuaHookStateData(hookId)
            {
                IsCreated = true, IsEnabled = true, IsDeleted = isDeleted,
                Name = name, EventName = "AgentTaskCompleted", Script = "-- not in the list"
            },
            StateMachineIds.Hooks, hookId);
        state.CurrentOrderNumber = orderNumber;
        state.LastUpdateTimestamp = Now.AddMinutes(minutes);
        return state;
    }
}
