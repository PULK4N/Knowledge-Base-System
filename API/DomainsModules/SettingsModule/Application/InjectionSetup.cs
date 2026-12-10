using Microsoft.Extensions.DependencyInjection;
using SettingsModule.Shared;

namespace SettingsModule.Application;

public static class InjectionSetup
{
    public static IServiceCollection RegisterSettingsModuleApplication(this IServiceCollection services)
    {
        services.AddScoped<SettingsState>();
        services.AddScoped<IHostActionWaitSettings, HostActionWaitSettings>();
        return services;
    }
}
