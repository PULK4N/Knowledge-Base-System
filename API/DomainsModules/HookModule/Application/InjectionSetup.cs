using HookModule.Application.Running;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedModule.DistributedMessaging.Hooks;

namespace HookModule.Application;

public static class InjectionSetup
{
    public static IServiceCollection RegisterHookModuleApplication(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<HooksOptions>().Bind(configuration.GetSection(HooksOptions.SectionName));
        // HooksOptions.Timeout covers the whole run, so the client adds no limit of its own.
        services.AddHttpClient(LuaHookRunner.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            // The default loggers write full addresses, and a webhook address is often a secret.
            .RemoveAllLoggers();
        services.AddSingleton<EventCatalog>();
        services.AddSingleton<LuaHookRunner>();
        services.AddScoped<LuaHooks>();
        services.AddScoped<IHookSource, LuaHookSource>();
        return services;
    }
}
