using Microsoft.Extensions.DependencyInjection;

namespace SandboxModule.Application;

public static class InjectionSetup
{
    public static IServiceCollection RegisterSandboxModuleApplication(this IServiceCollection services)
    {
        services.AddSingleton(provider => new HostActionWaiters(TimeProvider.System));
        services.AddScoped<AgentQueueSender>();
        return services;
    }
}
