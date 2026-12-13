using ActionModule.Shared.Models;
using EventSourcing.Core;
using MemoryModule.Application.DTOs;
using MemoryModule.Domain.Models;

namespace MemoryModule.Application.Queries.Prompts;

/// <summary>
/// Returns the tool calls of one prompt with their description, input and
/// response.
/// </summary>
public sealed class GetMemoryPromptToolCallsQuery(
    StateMachineHandler stateMachineHandler
) : MemoryStateQuery<List<MemoryPromptToolCallDto>?>(stateMachineHandler)
{
    public required Guid PromptId { get; set; }

    protected override async Task<List<MemoryPromptToolCallDto>?> ExecuteInternal(
        Executor executor
    )
    {
        var prompt = await GetPrompt(PromptId);

        return prompt?.ToolCalls
            .Select(
                (toolCall, index) => new MemoryPromptToolCallDto(
                    index,
                    toolCall.ToolName,
                    toolCall.ToolUseId,
                    ToolCallPayload.Description(toolCall.Payload),
                    ToolCallPayload.ShownJson(toolCall.Payload)
                )
            )
            .ToList();
    }
}
