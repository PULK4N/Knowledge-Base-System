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
}
