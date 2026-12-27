using System.Text.Json.Serialization;

namespace TaskModule.Application.DTOs;

/// <summary>How a script ended, as the runner reports it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ScriptOutcome>))]
public enum ScriptOutcome
{
    Succeeded,
    Failed,
    TimedOut,
    CouldNotStart,
    Interrupted
}
