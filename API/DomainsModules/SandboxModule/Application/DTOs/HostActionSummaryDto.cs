namespace SandboxModule.Application.DTOs;

/// <summary>A host action in the list: its name and the first line of its description.</summary>
public sealed record HostActionSummaryDto(string Name, string Description);
