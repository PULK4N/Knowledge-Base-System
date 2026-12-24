namespace PolicyModule.Application.DTOs;

public sealed record DefaultToolsPolicyDto(string Template, IReadOnlyDictionary<string, string> Variables);
