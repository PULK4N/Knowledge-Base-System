using EventSourcing.Core.Providers;
using EventSourcing.Shared.Containers;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Validators;

namespace MemoryModule.Domain.Tests;

[Collection("Memory definitions")]
public sealed class MemoryStateMachineDefinitionTests
{
    internal static readonly YamlStateMachineDefinitionProvider Definitions = LoadDefinitions();

    private static YamlStateMachineDefinitionProvider LoadDefinitions()
    {
        StateDataTypeContainer.AddStateDataType(typeof(MemoryStateData));
        StateDataTypeContainer.AddStateDataType(
            typeof(SessionAggregateMapStateData)
        );
        EventTypeContainer.AddEventType(typeof(CodexPromptHookRecordedV1));
        EventTypeContainer.AddEventType(typeof(MemorySandboxAssignedV1));
        EventTypeContainer.AddEventType(typeof(MemoryTaskAssignedV1));
        EventTypeContainer.AddEventType(typeof(SandboxSessionStartedV1));
        EventTypeContainer.AddEventType(typeof(MemoryRootTaskArchivedV1));
        EventTypeContainer.AddEventType(typeof(MemoryProjectAssignedV1));
        EventTypeContainer.AddEventType(typeof(CodexToolCallRecordedV1));
        EventTypeContainer.AddEventType(typeof(CodexCommentaryRecordedV1));
        EventTypeContainer.AddEventType(typeof(ClaudePromptHookRecordedV1));
        EventTypeContainer.AddEventType(typeof(ClaudeToolCallRecordedV1));
        EventTypeContainer.AddEventType(typeof(CodexMemoryMigratedV1));
        EventTypeContainer.AddEventType(typeof(ChatSummaryAddedV1));
        EventTypeContainer.AddEventType(typeof(ChatSummaryAddedV2));
        EventTypeContainer.AddEventType(typeof(MemoryRelationAddedV1));
        EventTypeContainer.AddEventType(typeof(MemoryAttachmentAddedV1));
        EventTypeContainer.AddEventType(typeof(PromptModelSetV1));
        EventTypeContainer.AddEventType(typeof(ClaudePromptUsageSetV1));
        EventTypeContainer.AddEventType(typeof(ClaudePromptUsageSetV2));
        EventTypeContainer.AddEventType(typeof(CodexPromptUsageSetV1));
        EventTypeContainer.AddEventType(typeof(CodexPromptUsageSetV2));
        EventValidatorContainer.AddEventValidator(typeof(PromptUsageMustBeValidValidator));
        EventValidatorContainer.AddEventValidator(typeof(MemorySandboxCanBeAssignedValidator));
        EventValidatorContainer.AddEventValidator(typeof(MemoryTaskCanBeAssignedValidator));
        EventValidatorContainer.AddEventValidator(typeof(SandboxSessionCanBeStartedValidator));
        EventValidatorContainer.AddEventValidator(typeof(MemoryRootTaskCanBeArchivedValidator));
        EventValidatorContainer.AddEventValidator(typeof(MemoryProjectCanBeAssignedValidator));
        EventValidatorContainer.AddEventValidator(typeof(PromptUsageMustNotBeSetValidator));
        EventTypeContainer.AddEventType(typeof(SessionAggregateMapAddedV1));
        EventValidatorContainer.AddEventValidator(
            typeof(SessionAggregateMappingMustNotExistValidator)
        );
        EventValidatorContainer.AddEventValidator(
            typeof(MemoryPromptMustExistValidator)
        );
        EventValidatorContainer.AddEventValidator(
            typeof(PromptModelMustNotBeSetValidator)
        );
        EventValidatorContainer.AddEventValidator(
            typeof(CommentaryMustNotBeRecordedValidator)
        );
        return new YamlStateMachineDefinitionProvider(
            Path.Combine(AppContext.BaseDirectory, "StateMachines")
        );
    }

    [Fact]
    public void Memory_events_trigger_search_and_summary_projections()
    {
        var provider = Definitions;
        var definition = provider.Get("memory-state-machine");

        Assert.Equal(nameof(MemoryStateData), definition.StateData);
        foreach (var eventName in new List<string> { nameof(ClaudePromptUsageSetV2), nameof(CodexPromptUsageSetV2) })
            Assert.Equal(
                [nameof(MemoryPromptMustExistValidator), nameof(PromptUsageMustNotBeSetValidator), nameof(PromptUsageMustBeValidValidator)],
                definition.Events[eventName].PreEventValidators
            );
        Assert.Contains(nameof(ChatSummaryAddedV1), definition.Events.Keys);
        Assert.Contains(nameof(ChatSummaryAddedV2), definition.Events.Keys);
        Assert.Equal(
            [nameof(MemoryPromptMustExistValidator)],
            definition.Events[nameof(MemoryAttachmentAddedV1)]
                .PreEventValidators
        );
        Assert.Equal(
            [
                nameof(MemoryPromptMustExistValidator),
                nameof(PromptModelMustNotBeSetValidator)
            ],
            definition.Events[nameof(PromptModelSetV1)].PreEventValidators
        );
        Assert.Equal(
            [nameof(CommentaryMustNotBeRecordedValidator)],
            definition.Events[nameof(CodexCommentaryRecordedV1)]
                .PreEventValidators
        );
        Assert.Equal(
            [
                nameof(MemoryTaskAssignedV1),
                nameof(SandboxSessionStartedV1),
                nameof(CodexPromptHookRecordedV1),
                nameof(CodexToolCallRecordedV1),
                nameof(CodexCommentaryRecordedV1),
                nameof(ClaudePromptHookRecordedV1),
                nameof(ClaudeToolCallRecordedV1),
                nameof(CodexMemoryMigratedV1),
                nameof(MemoryRelationAddedV1)
            ],
            definition.InitializationEvents
        );
        Assert.Equal(
            [
                nameof(MemorySearchProjector),
                nameof(MemorySummaryProjector),
                nameof(MemoryConversationProjector),
                nameof(MemoryToolCallProjector),
                nameof(MemoryEntityRelationProjector)
            ],
            definition.Projections
        );
        Assert.All(
            definition.Events.Values,
            eventDefinition => Assert.Empty(eventDefinition.Projections)
        );
        Assert.Equal(
            [
                nameof(MemoryTaskAssignedV1),
                nameof(MemoryRootTaskArchivedV1),
                nameof(CodexToolCallRecordedV1),
                nameof(CodexCommentaryRecordedV1),
                nameof(ClaudePromptHookRecordedV1),
                nameof(ClaudeToolCallRecordedV1)
            ],
            definition.Events
                .Where(pair => pair.Value.Hooks.SetEquals(["MemoryUpdatedHook"]))
                .Select(pair => pair.Key)
        );
        Assert.True(definition.Events[nameof(CodexPromptHookRecordedV1)].Hooks
            .SetEquals(["MemoryUpdatedHook", "AgentTaskSessionHook"]));
        Assert.All(
            definition.Events.Where(pair => pair.Key != nameof(CodexPromptHookRecordedV1)).Select(pair => pair.Value),
            eventDefinition => Assert.True(
                eventDefinition.Hooks.Count == 0
                    || eventDefinition.Hooks.SetEquals(["MemoryUpdatedHook"])
            )
        );

        var sessionMapDefinition = provider.Get(
            "memory-session-aggregate-map-state-machine"
        );
        Assert.Equal(
            [nameof(SessionAggregateMapAddedV1)],
            sessionMapDefinition.InitializationEvents
        );
    }

    private sealed class MemorySearchProjector;
    private sealed class MemorySummaryProjector;
    private sealed class MemoryConversationProjector;
    private sealed class MemoryToolCallProjector;
    private sealed class MemoryEntityRelationProjector;
}
