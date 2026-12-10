namespace SettingsModule.Shared;

/// <summary>The default wait in minutes and its allowed range; the default applies until the setting is saved.</summary>
public static class HostActionWaitLimits
{
    public const int DefaultMinutes = 50;
    public const int MinMinutes = 1;
    public const int MaxMinutes = 1440;
}
