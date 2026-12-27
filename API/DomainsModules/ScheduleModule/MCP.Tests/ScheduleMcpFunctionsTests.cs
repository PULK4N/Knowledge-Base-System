using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using ScheduleModule.Application.Commands;
using ScheduleModule.Application.Queries;
using ScheduleModule.Application.Tests;
using TaskModule.Application.Tests;

namespace ScheduleModule.MCP.Tests;

public sealed class ScheduleMcpFunctionsTests
{
    [Theory]
    [InlineData("schedule_list", "", "projectId,status,search,page,pageSize")]
    [InlineData("schedule_get", "scheduleId", "")]
    [InlineData("schedule_preview", "cron,timeZone", "")]
    [InlineData("schedule_create", "schedule", "")]
    [InlineData("schedule_update", "scheduleId,revision,schedule", "")]
    [InlineData("schedule_pause", "scheduleId,revision", "")]
    [InlineData("schedule_resume", "scheduleId,revision", "")]
    [InlineData("schedule_cancel", "scheduleId,revision", "")]
    [InlineData("schedule_run_start", "scheduleId,revision", "")]
    [InlineData("schedule_run_list", "scheduleId", "page,pageSize")]
    public void Each_tool_asks_only_for_what_the_agent_chooses(string name, string required, string optional)
    {
        var schema = Assert.Single(ScheduleMcpFunctions.Create(), tool => tool.Name == name).JsonSchema;
        var requiredNames = schema.TryGetProperty("required", out var values)
            ? values.EnumerateArray().Select(value => value.GetString()!).ToList()
            : [];

        Assert.Equal(Names(required), requiredNames);
        Assert.Equal(Names(required).Concat(Names(optional)),
            schema.GetProperty("properties").EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public async Task Administrator_agent_manages_a_schedule_with_json_arguments()
    {
        var world = await ScheduleTestWorld.Create();
        var services = Services(world, AgentTaskTestWorld.Administrator);

        var created = await Call(services, "schedule_create", new { schedule = Input(world, "Nightly") });
        var id = created.GetProperty("id").GetGuid();
        var updated = await Call(services, "schedule_update",
            new { scheduleId = id, revision = Revision(created), schedule = Input(world, "Morning") });
        var paused = await Call(services, "schedule_pause", new { scheduleId = id, revision = Revision(updated) });
        var list = await Call(services, "schedule_list", new { status = "Paused", search = "morn" });
        var resumed = await Call(services, "schedule_resume", new { scheduleId = id, revision = Revision(paused) });
        var run = await Call(services, "schedule_run_start", new { scheduleId = id, revision = Revision(resumed) });
        var runs = await Call(services, "schedule_run_list", new { scheduleId = id });
        var read = await Call(services, "schedule_get", new { scheduleId = id });
        var cancelled = await Call(services, "schedule_cancel", new { scheduleId = id, revision = Revision(read) });

        Assert.Equal("Morning", Assert.Single(Items(list)).GetProperty("name").GetString());
        Assert.Equal(run.GetProperty("taskId").GetGuid(), Assert.Single(Items(runs)).GetProperty("taskId").GetGuid());
        var script = read.GetProperty("steps")[0].GetProperty("scripts")[0];
        Assert.Equal(("make", 5), (script.GetProperty("script").GetString(), script.GetProperty("timeoutMinutes").GetInt32()));
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        var times = await Call(services, "schedule_preview", new { cron = "0 7 * * *", timeZone = "UTC" });
        Assert.Equal(3, times.GetArrayLength());
    }

    [Fact]
    public async Task Agent_in_a_sandbox_is_refused_even_as_an_administrator()
    {
        var world = await ScheduleTestWorld.Create();
        var before = world.Tasks.Store.Written.Count;
        var sandboxAdministrator = new Executor
        {
            Id = AgentTaskTestWorld.Administrator.Id,
            IsAdministrator = true,
            SandboxSession = world.Tasks.Supervisor.SandboxSession
        };

        foreach (var executor in new List<Executor> { world.Tasks.Lead, sandboxAdministrator })
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Call(
                Services(world, executor), "schedule_create", new { schedule = Input(world, "Nightly") }));

        Assert.Equal(before, world.Tasks.Store.Written.Count);
    }

    private static object Input(ScheduleTestWorld world, string name) => new
    {
        name,
        projectId = world.Tasks.ProjectId.Value,
        cron = "0 7 * * *",
        timeZone = "UTC",
        runAt = (string?)null,
        steps = new List<object>
        {
            new
            {
                agents = new List<object>
                {
                    new
                    {
                        sandboxId = world.Tasks.SandboxId.Value, agentId = world.Tasks.LeadId, prompt = "Build.",
                        includeEarlierResults = false
                    }
                },
                scripts = new List<object>
                {
                    new { repositoryPath = "/repo", shell = "bash", script = "make", timeoutMinutes = 5 }
                }
            }
        }
    };

    private static ServiceProvider Services(ScheduleTestWorld world, Executor executor) =>
        new ServiceCollection()
            .AddSingleton<TimeProvider>(world.Clock)
            .AddSingleton(world.Schedules).AddSingleton(world.Sequences).AddSingleton(world.Runner)
            .AddTransient<SaveScheduleCommand>().AddTransient<ChangeScheduleStatusCommand>()
            .AddTransient<RunScheduleCommand>().AddTransient<GetScheduleQuery>().AddTransient<ListSchedulesQuery>()
            .AddTransient<ListScheduleRunsQuery>().AddTransient<PreviewScheduleQuery>()
            .AddSingleton<IExecutorProvider>(new FixedExecutor(executor))
            .BuildServiceProvider();

    private static async Task<JsonElement> Call(IServiceProvider services, string tool, object arguments)
    {
        var function = ScheduleMcpFunctions.Create().Single(item => item.Name == tool);
        var values = JsonSerializer.SerializeToElement(arguments).EnumerateObject()
            .ToDictionary(property => property.Name, property => (object?)property.Value);
        return (JsonElement)(await function.InvokeAsync(new AIFunctionArguments(values) { Services = services }))!;
    }

    private static uint Revision(JsonElement schedule) => schedule.GetProperty("revision").GetUInt32();

    private static List<JsonElement> Items(JsonElement page) => page.GetProperty("items").EnumerateArray().ToList();

    private static List<string> Names(string names) =>
        names.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

    private sealed class FixedExecutor(Executor executor) : IExecutorProvider
    {
        public Task<Executor> GetExecutor() => Task.FromResult(executor);
    }
}
