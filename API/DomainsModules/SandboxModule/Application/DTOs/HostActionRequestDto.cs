using ProjectModule.Shared;
using SandboxModule.Domain;
using SandboxModule.Shared;

namespace SandboxModule.Application.DTOs;

/// <summary>What the runner needs to run a request. <see cref="OutputFolder"/> is relative to the repository.</summary>
public sealed record HostActionRequestDto(
    Guid Id,
    Guid ProjectId,
    string ActionName,
    string RepositoryPath,
    string Shell,
    string Script,
    ActionWeight Weight,
    double TimeoutSeconds,
    HostActionRequestStatus Status,
    Guid? RunnerId,
    Guid AgentId,
    DateTime RequestedAt,
    string OutputFolder
)
{
    public static HostActionRequestDto FromStateData(HostActionRequestStateData request) =>
        new(
            request.Id.Value,
            request.ProjectId.Value,
            request.ActionName,
            request.RepositoryPath,
            request.Shell,
            request.Script,
            request.Weight,
            request.Timeout.TotalSeconds,
            request.Status,
            request.RunnerId.Value == Guid.Empty ? null : request.RunnerId.Value,
            request.AgentId.Value,
            request.RequestedAt,
            ".sandbox/" + HostActionOutput.FolderName(request.ActionName, request.Id.Value)
        );
}
