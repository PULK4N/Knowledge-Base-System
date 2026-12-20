using ProjectModule.Shared;
using EventSourcing.Shared.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using SandboxModule.Application.Hooks;

namespace SandboxModule.Application;

public static class InjectionSetup
{
    public static IServiceCollection RegisterSandboxModuleApplication(this IServiceCollection services)
    {
        services.AddSingleton<HostActionWaiters>();
        services.AddScoped<SandboxProjects>();
        services.AddScoped<Tasks.SandboxTasks>();
        services.AddScoped<Tasks.TaskCompletion>();
        services.AddScoped<Tasks.AgentResultFormatter>();
        services.AddScoped<IEventHook, SandboxTaskQueueHook>();
        services.AddScoped<Tasks.TaskDelegation>();
        services.AddScoped<ISandboxSessionValidator>(provider => provider.GetRequiredService<SandboxProjects>());
        services.AddScoped<IEventHook, SandboxAgentQueueHook>();
        return services;
    }
}
