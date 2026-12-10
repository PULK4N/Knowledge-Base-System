namespace SettingsModule.Shared;

/// <summary>How long a host action wait blocks before it answers that the request is still running.</summary>
public interface IHostActionWaitSettings
{
    Task<TimeSpan> GetDefaultWaitTime();
}
