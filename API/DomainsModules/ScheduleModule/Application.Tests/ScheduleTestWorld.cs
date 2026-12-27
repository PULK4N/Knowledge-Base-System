using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using Microsoft.Extensions.DependencyInjection;
using ProjectModule.Application;
using ProjectModule.Shared;
using ScheduleModule.Application.Commands;
using ScheduleModule.Application.DTOs;
using ScheduleModule.Domain;
using SharedModule.Constants;
using TaskModule.Application;
using TaskModule.Application.DTOs;
using TaskModule.Application.Tests;

namespace ScheduleModule.Application.Tests;

/// <summary>Schedules on top of the task test world, with a clock the test moves.</summary>
internal sealed class ScheduleTestWorld
{
    static ScheduleTestWorld()
    {
        AgentTaskTestWorld.OtherStateData[StateMachineIds.Schedules] = id => new ScheduleStateData(id);
        new ServiceCollection().RegisterEventSourcingCore(typeof(ScheduleStateData).Assembly);
    }

    private ScheduleTestWorld(AgentTaskTestWorld tasks)
    {
        Tasks = tasks;
        Sequences = new SequenceFactory(tasks.Reader, new SandboxProjects(tasks.Handler));
        Schedules = new Schedules(tasks.Handler);
        Runner = new ScheduleRunner(tasks.Handler, tasks.Reader, Sequences, Clock);
    }

    public AgentTaskTestWorld Tasks { get; }
    public TestClock Clock { get; } = new();
    public SequenceFactory Sequences { get; }
    public Schedules Schedules { get; }
    public ScheduleRunner Runner { get; }

    public static async Task<ScheduleTestWorld> Create() => new(await AgentTaskTestWorld.Create());

    public ScheduleInput Input(string? cron, DateTimeOffset? runAt) =>
        new(" Nightly ", Tasks.ProjectId.Value, cron, "UTC", runAt,
            [new([new(Tasks.SandboxId.Value, Tasks.LeadId, "Build.", false)], []),
             new([new(Tasks.SandboxId.Value, Tasks.WorkerId, "Check.", true)], [])]);

    public SaveScheduleCommand Save(ScheduleInput input) =>
        new(Schedules, Sequences, Clock) { Input = input };

    public Task<ScheduleDto> Create(string? cron, DateTimeOffset? runAt) =>
        Save(Input(cron, runAt)).Execute(AgentTaskTestWorld.Administrator);

    public Task<ScheduleDto> Change(ScheduleDto schedule, ScheduleStatus status) =>
        new ChangeScheduleStatusCommand(Schedules, Clock) { Id = schedule.Id, Revision = schedule.Revision, Status = status }
            .Execute(AgentTaskTestWorld.Administrator);

    /// <summary>One automatic run, as the worker does it.</summary>
    public async Task<ScheduleRunDto> RunDue(Guid scheduleId) =>
        await Runner.Run(await Schedules.Get(scheduleId),
            EventExecutor.FromDatabaseGuid(StateDataAggregateIds.AdministratorAccount), manual: false);

    public sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 4, 6, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
