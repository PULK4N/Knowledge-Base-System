namespace HookModule.Application.DTOs;

/// <summary>An event family and its versions; a hook can be linked to either.</summary>
public sealed record HookEventDto(string Family, string StateMachineId, List<string> Versions);
