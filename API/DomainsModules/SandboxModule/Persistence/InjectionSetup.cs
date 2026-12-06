using EventSourcing.Shared.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using SandboxModule.Application.Persistence;

namespace SandboxModule.Persistence;

public static class InjectionSetup
{
    public static IServiceCollection RegisterSandboxModulePersistence(this IServiceCollection services)
    {
        services.AddScoped<SandboxRequestRepository>();
        services.AddScoped<ISandboxRequestRepository>(serviceProvider =>
            serviceProvider.GetRequiredService<SandboxRequestRepository>());
        services.AddScoped<IProjector, HostActionRequestProjector>();
        return services;
    }
}
