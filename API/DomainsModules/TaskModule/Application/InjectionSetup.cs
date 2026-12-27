using TaskModule.Application.Hooks;
using EventSourcing.Shared.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace TaskModule.Application;

public static class InjectionSetup
{
    public static IServiceCollection RegisterTaskModuleApplication(this IServiceCollection services)
    {
        services.AddScoped<TaskReader>();
        services.AddScoped<SequenceFactory>();
        services.AddScoped<CallerSessions>();
        services.AddScoped<DelegationTargets>();
        services.AddScoped<IEventHook, AgentTaskQueueHook>();
        services.AddScoped<IEventHook, ScriptTaskQueueHook>();
        services.AddScoped<IEventHook, AgentTaskSessionHook>();
        return services;
    }
}
