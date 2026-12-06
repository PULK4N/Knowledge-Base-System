using System.Text.Json.Serialization;

namespace ProjectModule.Shared;

/// <summary>
/// How a host runner schedules an action. Only one <see cref="Heavy"/> action runs at a time on a
/// host, across all repositories; <see cref="None"/> actions are only limited per repository folder.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActionWeight
{
    None,
    Heavy
}
