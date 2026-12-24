using ProjectModule.Shared;

namespace SandboxModule.Application.DTOs;

/// <summary>
/// One run of a host action, as it travels on the repository's queue to the runner and back with the outcome.
/// The script and the result template are copied in, so later edits to the action never change a queued run.
/// <see cref="OutputFolder"/> is relative to the repository. <see cref="SendResult"/> is the action's Interrupt
/// option: an agent whose turn goes on reads the output folder instead of getting a message.
/// </summary>
public sealed record HostActionRequestDto(
    Guid Id,
    Guid ProjectId,
    string ActionName,
    string RepositoryPath,
    string Shell,
    string Script,
    ActionWeight Weight,
    double TimeoutSeconds,
    string OutputFolder,
    Guid AgentId,
    Guid SessionId,
    Guid? SandboxId,
    string ResultMessage,
    bool SendResult
);
