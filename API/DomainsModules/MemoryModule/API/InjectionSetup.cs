using EventSourcing.Shared.Interfaces;
using MemoryModule.API.Hooks;
using Microsoft.Extensions.DependencyInjection;

namespace MemoryModule.API;

public static class InjectionSetup
{
    public static IServiceCollection RegisterMemoryModuleApi(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddScoped<IEventHook, MemoryUpdatedHook>();

        return services;
    }
}
