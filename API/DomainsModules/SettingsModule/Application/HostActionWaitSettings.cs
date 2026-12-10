using SettingsModule.Shared;

namespace SettingsModule.Application;

public sealed class HostActionWaitSettings(SettingsState settings) : IHostActionWaitSettings
{
    public async Task<TimeSpan> GetDefaultWaitTime() =>
        TimeSpan.FromMinutes(DefaultWaitMinutes(await settings.Get()));

    public static int DefaultWaitMinutes(Domain.SettingsStateData? state) =>
        state?.HostActionDefaultWaitMinutes ?? HostActionWaitLimits.DefaultMinutes;
}
