using System.Collections.Immutable;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using SandboxModule.Domain;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;
using SharedModule.Constants;

namespace SandboxModule.Application.Commands;

/// <summary>Records how a claimed run ended; the agent queue hook then tells the requesting thread.</summary>
public sealed class CompleteHostActionRequestCommand(
    StateMachineHandler stateMachineHandler
) : RunnerCommand<object>
{
    public HostActionOutcome Outcome { get; set; }

    /// <summary>Missing when the command never started.</summary>
    public int? ExitCode { get; set; }

    public double DurationSeconds { get; set; }

    /// <summary>File names found in the output folder.</summary>
    public List<string> Files { get; set; } = [];

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        var requestId = AggregateId.FromDatabaseGuid(RequestId);
        var request = (await stateMachineHandler.GetByAggregateId(requestId))?.StateData
            as HostActionRequestStateData
            ?? throw new InvalidOperationException($"Host action request '{RequestId}' does not exist.");

        await stateMachineHandler.ExecuteEvents(EventPayload.Create(
            executor.Id,
            requestId,
            StateMachineIds.SandboxRequest,
            new HostActionCompletedV1(
                Outcome, ExitCode, DurationSeconds, HostActionOutput.ContainerDir(request.ActionName, RequestId),
                Files.Where(file => !string.IsNullOrWhiteSpace(file)).ToImmutableArray())
        ));

        return new { ok = true };
    }
}
