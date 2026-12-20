using AgentTaskModule.Application.Hooks;
using EventSourcing.Shared.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace AgentTaskModule.Application;

public static class InjectionSetup
{
    public static IServiceCollection RegisterAgentTaskModuleApplication(this IServiceCollection services)
    {
        services.AddScoped<AgentTaskReader>();
        services.AddScoped<CallerSessions>();
        services.AddScoped<DelegationTargets>();
        services.AddScoped<IEventHook, AgentTaskQueueHook>();
        services.AddScoped<IEventHook, AgentTaskSessionHook>();
        return services;
    }
}
