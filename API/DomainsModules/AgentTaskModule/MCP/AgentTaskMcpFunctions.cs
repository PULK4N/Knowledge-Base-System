using ActionModule.Shared;
using AgentTaskModule.Application.Commands;
using AgentTaskModule.Application.DTOs;
using AgentTaskModule.Application.Queries;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace AgentTaskModule.MCP;

public static class AgentTaskMcpFunctions
{
    public static List<AIFunction> Create() =>
    [
        AIFunctionFactory.Create(Spawn, Options("agent_spawn",
            "Delegate one or more tasks by agent username and prompt. Each starts a new session. Success interrupts this turn.")),
        AIFunctionFactory.Create(Send, Options("agent_send",
            "Reopen one finished direct child in its original session. Success interrupts this turn.")),
        AIFunctionFactory.Create(AddNote, Options("task_note_add", "Append a note to your current task.")),
        AIFunctionFactory.Create(ReadNotes, Options("task_notes_read",
            "Read notes by task ID for your task or a descendant. Optionally include the entire branch."))
    ];

    private static AIFunctionFactoryOptions Options(string name, string description) => new()
    {
        Name = name,
        Description = description,
        ConfigureParameterBinding = parameter => parameter.Name is "sessionId"
            ? new AIFunctionFactoryOptions.ParameterBindingOptions { ExcludeFromSchema = true }
            : default
    };

    private static async Task<DelegationResult> Spawn(
        IServiceProvider services, List<SpawnAgentTaskDto> tasks, Guid sessionId)
    {
        var command = services.GetRequiredService<SpawnAgentsCommand>();
        command.Tasks = tasks;
        command.SessionId = sessionId;
        return await command.Execute(await services.GetRequiredService<IExecutorProvider>().GetExecutor());
    }

    private static async Task<DelegationResult> Send(
        IServiceProvider services, Guid taskId, string message, Guid sessionId)
    {
        var command = services.GetRequiredService<SendAgentCommand>();
        command.TaskId = taskId;
        command.Message = message;
        command.SessionId = sessionId;
        return await command.Execute(await services.GetRequiredService<IExecutorProvider>().GetExecutor());
    }

    private static async Task<bool> AddNote(IServiceProvider services, string content, Guid sessionId)
    {
        var command = services.GetRequiredService<AddAgentTaskNoteCommand>();
        command.SessionId = sessionId;
        command.Content = content;
        return await command.Execute(await services.GetRequiredService<IExecutorProvider>().GetExecutor());
    }

    private static async Task<List<AgentTaskNotesDto>> ReadNotes(
        IServiceProvider services, Guid taskId, bool includeDescendants, Guid sessionId)
    {
        var query = services.GetRequiredService<ReadAgentTaskNotesQuery>();
        query.SessionId = sessionId;
        query.TaskId = taskId;
        query.IncludeDescendants = includeDescendants;
        return await query.Execute(await services.GetRequiredService<IExecutorProvider>().GetExecutor());
    }
}
