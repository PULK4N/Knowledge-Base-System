using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Models;
using MemoryModule.Domain.Events;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Tests;

internal sealed class TestStateMachineDefinitionProvider
    : IStateMachineDefinitionProvider
{
    private readonly Dictionary<string, StateMachineDefinition> _definitions =
        new[]
        {
            new StateMachineDefinition
            {
                Id = StateMachineIds.Memory,
                InitializationEvents =
                [
                    nameof(CodexPromptHookRecordedV1),
                    nameof(CodexToolCallRecordedV1),
                    nameof(CodexCommentaryRecordedV1),
                    nameof(ClaudePromptHookRecordedV1),
                    nameof(ClaudeToolCallRecordedV1),
                    nameof(CodexMemoryMigratedV1),
                    nameof(MemoryRelationAddedV1)
                ]
            },
            new StateMachineDefinition
            {
                Id = StateMachineIds.SessionAggregateMap,
                InitializationEvents =
                [
                    nameof(SessionAggregateMapAddedV1)
                ]
            }
        }.ToDictionary(definition => definition.Id);

    public StateMachineDefinition Get(string stateMachineId) =>
        _definitions[stateMachineId];

    public IReadOnlyCollection<StateMachineDefinition> GetAll() =>
        _definitions.Values;
}
