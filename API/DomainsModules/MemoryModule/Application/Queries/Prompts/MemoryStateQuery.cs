using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;

namespace MemoryModule.Application.Queries.Prompts;

/// <summary>
/// Reads one memory through <see cref="StateMachineHandler.GetByAggregateId"/>,
/// which the API serves from the cached aggregate state. Live updates are
/// pushed by an event hook that can run before the projections are saved, so
/// these reads must not use projections.
/// </summary>
public abstract class MemoryStateQuery<TResult>(
    StateMachineHandler stateMachineHandler
) : Query<TResult>
{
    public required Guid MemoryId { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(MemoryId != Guid.Empty);

    protected async Task<MemoryStateData?> GetMemory() =>
        await GetStateData(MemoryId) is MemoryStateData { IsDeleted: false } memory
            ? memory
            : null;

    /// <summary>Any aggregate's cached state, such as the project a memory names.</summary>
    protected async Task<object?> GetStateData(Guid aggregateId) =>
        (await stateMachineHandler.GetByAggregateId(AggregateId.FromDatabaseGuid(aggregateId)))?.StateData;

    protected async Task<ChatPrompt?> GetPrompt(Guid promptId)
    {
        var memory = await GetMemory();

        return memory is not null
            && memory.ChatPrompts.TryGetValue(new PromptId(promptId), out var prompt)
            ? prompt
            : null;
    }
}
