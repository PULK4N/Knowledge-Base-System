using ActionModule.Shared;
using ActionModule.Shared.Models;
using SettingsModule.Application.DTOs;

namespace SettingsModule.Application.Queries;

/// <summary>The host action wait setting; the default until it is first saved, null before the settings exist.</summary>
public sealed class GetHostActionWaitSettingsQuery(SettingsState settings) : Query<HostActionWaitSettingsDto?>
{
    protected override async Task<HostActionWaitSettingsDto?> ExecuteInternal(Executor executor)
    {
        var state = await settings.Get();
        return state is null ? null : new(HostActionWaitSettings.DefaultWaitMinutes(state));
    }
}
