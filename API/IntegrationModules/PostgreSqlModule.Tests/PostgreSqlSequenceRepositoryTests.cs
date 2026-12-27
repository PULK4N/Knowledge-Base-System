using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using Microsoft.EntityFrameworkCore;
using ProjectModule.Shared;
using TaskModule.Application.DTOs;
using TaskModule.Application.Queries;
using TaskModule.Domain;
using TaskModule.Persistence;
using Xunit;

namespace PostgreSqlModule.Tests;

public sealed class PostgreSqlSequenceRepositoryTests
{
    private static readonly Guid Project = Guid.Parse("20000000-0000-0000-0000-000000000000");
    private static readonly DateTime Now = new(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc);

    [PostgreSqlFact]
    public async Task Projected_sequences_can_be_filtered_and_an_old_delivery_never_replaces_newer_progress()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await using var context = database.CreateDbContext();
        var repository = new PostgreSqlSequenceRepository(context);
        var projector = new SequenceListProjector(repository);
        var running = State("Nightly build", 1, TaskRunStatus.Running, 2, Now);
        var completed = State("Weekly review", 2, TaskRunStatus.Completed, 6, Now.AddMinutes(1));

        await projector.Update([running, completed, State("Chat", 0, TaskRunStatus.Running, 1, Now)]);
        await projector.Update([running, completed]);

        Assert.Equal(["Weekly review", "Nightly build"], await Names(null, null, null));
        Assert.Equal(["Nightly build"], await Names(Project, false, "NIGHT"));
        Assert.Equal(["Weekly review"], await Names(null, true, null));
        Assert.Empty(await Names(Guid.NewGuid(), null, null));

        await projector.Update([State("Weekly review", 1, TaskRunStatus.Running, 3, Now, completed.AggregateId)]);
        Assert.Equal(["Weekly review"], await Names(null, true, null));

        await projector.Update([State("Broken build", 1, TaskRunStatus.Failed, 4, Now.AddMinutes(-1))]);
        Assert.Equal(["Weekly review", "Broken build"], await Names(null, true, null));
        Assert.True((await context.Set<SequenceEntry>().SingleAsync(entry => entry.Name == "Broken build")).IsFailed);
        Assert.False((await context.Set<SequenceEntry>().SingleAsync(entry => entry.Name == "Weekly review")).IsFailed);

        async Task<List<string>> Names(Guid? projectId, bool? isCompleted, string? search) =>
            (await repository.Search(new(new PageRequest(1, 10), search, new SequenceFilters(projectId, isCompleted),
                new SortRequest<SequenceSort>(SequenceSort.UpdatedAt, SortDirection.Descending))))
            .Items.Select(item => item.Name).ToList();
    }

    [PostgreSqlFact]
    public async Task Migrations_create_the_table_the_model_uses()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await using var context = database.CreateDbContext();
        await context.Database.EnsureDeletedAsync();
        await context.Database.MigrateAsync();

        await new SequenceListProjector(new PostgreSqlSequenceRepository(context)).Update([State("One", 1, TaskRunStatus.Running, 2, Now)]);

        Assert.Equal("One", (await context.Set<SequenceEntry>().SingleAsync()).Name);
    }

    private static StateInfo State(string name, int step, TaskRunStatus status, uint order, DateTime updatedAt, AggregateId? id = null)
    {
        var taskId = id ?? AggregateId.FromDatabaseGuid(Guid.NewGuid());
        var stateInfo = StateInfo.Create(new TaskStateData(taskId)
        {
            Name = name, ProjectId = new ProjectId(Project), CurrentStepNumber = step, CreatedAt = Now,
            Status = status
        }, "agent-task-state-machine", taskId);
        stateInfo.CurrentOrderNumber = order;
        stateInfo.LastUpdateTimestamp = updatedAt;
        return stateInfo;
    }
}
