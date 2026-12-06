using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Events;

public interface IHostActionCompleted : IEvent;

/// <summary>
/// How the run ended. <see cref="ExitCode"/> is missing when the command never started;
/// <see cref="Files"/> are the file names the runner found in the output folder.
/// </summary>
public readonly record struct HostActionCompletedV1(
    HostActionOutcome Outcome,
    int? ExitCode,
    double DurationSeconds,
    string OutputDir,
    ImmutableArray<string> Files
) : IHostActionCompleted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var request = (HostActionRequestStateData)stateData;
        request.Status = HostActionRequestStatus.Completed;
        request.Outcome = Outcome;
        request.ExitCode = ExitCode;
        request.DurationSeconds = DurationSeconds;
        request.OutputDir = OutputDir;
        request.Files = Files.ToList();
        request.CompletedAt = eventExecutionInfo.Timestamp;
        return request;
    }
}
