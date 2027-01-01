using EventSourcing.Shared.Interfaces;
using HookModule.Application.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace HookModule.Persistence;

public static class InjectionSetup
{
    public static IServiceCollection RegisterHookModulePersistence(this IServiceCollection services)
    {
        services.AddScoped<LuaHookListRepository>();
        services.AddScoped<ILuaHookListRepository>(serviceProvider =>
            serviceProvider.GetRequiredService<LuaHookListRepository>());
        services.AddScoped<IProjector, LuaHookListProjector>();
        return services;
    }
}
