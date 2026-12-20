using ActionModule.Shared;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Queries;

namespace SandboxModule.MCP;

internal static class TaskMcpFunctions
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
        ConfigureParameterBinding = parameter => parameter.Name is "sessionId" or "turnId"
            ? new AIFunctionFactoryOptions.ParameterBindingOptions { ExcludeFromSchema = true }
            : default
    };

    private static async Task<DelegationResult> Spawn(
        IServiceProvider services, List<SpawnTaskDto> tasks, Guid sessionId, Guid turnId)
    {
        var command = services.GetRequiredService<SpawnAgentsCommand>();
        command.Tasks = tasks;
        command.SessionId = sessionId;
        command.TurnId = turnId;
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
        var command = services.GetRequiredService<AddTaskNoteCommand>();
        command.SessionId = sessionId;
        command.Content = content;
        return await command.Execute(await services.GetRequiredService<IExecutorProvider>().GetExecutor());
    }

    private static async Task<List<TaskNotesDto>> ReadNotes(
        IServiceProvider services, Guid taskId, Guid sessionId, bool? includeDescendants = null)
    {
        var query = services.GetRequiredService<ReadTaskNotesQuery>();
        query.SessionId = sessionId;
        query.TaskId = taskId;
        query.IncludeDescendants = includeDescendants is true;
        return await query.Execute(await services.GetRequiredService<IExecutorProvider>().GetExecutor());
    }
}
