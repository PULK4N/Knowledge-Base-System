using System.Text.Json.Serialization;

namespace SandboxModule.Shared;

[JsonConverter(typeof(JsonStringEnumConverter<HostActionRequestStatus>))]
public enum HostActionRequestStatus
{
    Requested,
    Claimed,
    Completed
}
