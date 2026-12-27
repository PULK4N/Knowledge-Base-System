using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;
using TaskModule.Application.DTOs;

namespace TaskModule.Application.Commands;

public sealed class StartAgentSequenceCommand(
    StateMachineHandler handler, TaskReader reader, ISandboxSessionValidator sandboxes) : Command<Guid>
{
    public Guid ProjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<SequenceStepDto> Steps { get; set; } = [];

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator && executor.SandboxSession is null);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(SequenceFactory.IsValid(ProjectId, Steps));

    protected override async Task<Guid> ExecuteInternal(Executor executor)
    {
        var projectId = new ProjectId(ProjectId);
        await new SequenceFactory(reader, sandboxes).CheckAgents(projectId, Steps);
        var taskId = AggregateId.New();
        var name = string.IsNullOrWhiteSpace(Name) ? "Agent sequence" : Name.Trim();
        await handler.ExecuteEvents(SequenceFactory.Start(executor.Id, taskId, projectId, name, Steps));
        return taskId.Value;
    }
}
