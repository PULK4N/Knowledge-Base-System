using ActionModule.Shared.Models;
using PolicyModule.Application.Commands;
using PolicyModule.Application.Queries;
using EventSourcing.Shared.Models;
using PolicyModule.Domain;
using PolicyModule.Domain.Events;
using SharedModule.Constants;

namespace PolicyModule.Application.Tests;

public sealed partial class PolicyCommandTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData(" ", true)]
    [InlineData("{{wrong_scripts}}", false)]
    [InlineData("{{skill_scripts", false)]
    [InlineData("{{task_scripts}}{{skill_scripts}}{{task_scripts}}", true)]
    public async Task Template_validation_controls_writes(string template, bool valid)
    {
        var store = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(store);
        Task Save() => handler.ExecuteEvents(UpdateTemplate(template));
        if (valid)
            await Save();
        else
            await Assert.ThrowsAsync<EventSourcing.Shared.Exceptions.EventValidationException>(Save);
        Assert.Equal(valid ? 1 : 0, store.WriteCount);
    }

    private static EventPayload UpdateTemplate(string template) =>
        EventPayload.Create(
            Executor.Id,
            AggregateId.FromDatabaseGuid(StateDataAggregateIds.GeneralPolicies),
            StateMachineIds.GeneralPolicies,
            new DefaultToolsPolicyUpdatedV1(template)
        );

    [Fact]
    public async Task Template_replays_in_order_without_creating_general_policies()
    {
        var store = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(store);
        var id = AggregateId.FromDatabaseGuid(StateDataAggregateIds.GeneralPolicies);
        foreach (var text in new[] { "First", "{{skill_scripts}}" })
        {
            await handler.ExecuteEvents(UpdateTemplate(text));
            var replay = CreateCalculator().Calculate(store.GetStoredEvents(id), []);
            var state = Assert.IsType<GeneralPoliciesStateData>(replay.StateData);
            Assert.Equal(text, state.DefaultToolsPolicy);
            Assert.Empty(state.Policies);
        }
    }

    [Fact]
    public async Task Settings_require_an_administrator_and_return_the_latest_template()
    {
        var store = new CapturingEventStoreWithOutbox();
        var admin = new Executor { Id = Executor.Id, IsAdministrator = true };
        var query = new GetDefaultToolsPolicyQuery(CreateCalculator(), store);
        var command = new UpdateDefaultToolsPolicyCommand(CreateHandler(store))
        {
            Template = "{{skill_scripts}}"
        };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => query.Execute(Executor));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => command.Execute(Executor));
        Assert.Equal(0, store.WriteCount);
        var settings = await query.Execute(admin);
        Assert.Empty(settings.Template);
        Assert.Contains("update.py", settings.Variables[command.Template]);
        Assert.Equal(settings.Variables[command.Template], ScriptGroups.Expand(command.Template));
        Assert.Contains("sandbox/", settings.Variables["{{project_scripts}}"]);
        Assert.Contains("agent_spawn.py", settings.Variables["{{task_scripts}}"]);
        Assert.Contains("preview.py", settings.Variables["{{schedule_scripts}}"]);
        await command.Execute(admin);
        Assert.Equal(command.Template, (await query.Execute(admin)).Template);
    }

    [Fact]
    public void Script_groups_include_all_operations_and_expand_repeated_variables()
    {
        var text = ScriptGroups.Expand("{{policy_scripts}}+{{policy_scripts}}");
        var trees = text.Split('+');
        Assert.Equal(trees[0], trees[1]);
        Assert.Contains("general/", trees[0]);
        Assert.Contains("update.py", trees[0]);
        Assert.Contains("delete.py", trees[0]);
        Assert.DoesNotContain("scripts/", trees[0]);
        Assert.DoesNotContain("{{", text);
    }
}
