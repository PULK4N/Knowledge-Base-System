using System.ComponentModel.DataAnnotations;
using SettingsModule.Shared;

namespace SettingsModule.API.Requests;

public sealed record UpdateHostActionWaitSettingsRequest
{
    [Range(HostActionWaitLimits.MinMinutes, HostActionWaitLimits.MaxMinutes)]
    public int DefaultWaitMinutes { get; init; }
}
