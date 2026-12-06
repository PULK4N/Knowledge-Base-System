using System.Text.Json.Serialization;

namespace SandboxModule.Shared;

/// <summary>How a host action ended, as the runner reports it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HostActionOutcome>))]
public enum HostActionOutcome
{
    Succeeded,
    Failed,
    TimedOut,
    CouldNotStart
}

public static class HostActionOutcomeText
{
    /// <summary>The value the <c>{status}</c> placeholder shows: succeeded, failed, timedOut, couldNotStart.</summary>
    public static string ToTemplateValue(this HostActionOutcome outcome) =>
        outcome switch
        {
            HostActionOutcome.Succeeded => "succeeded",
            HostActionOutcome.Failed => "failed",
            HostActionOutcome.TimedOut => "timedOut",
            HostActionOutcome.CouldNotStart => "couldNotStart",
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null)
        };
}
