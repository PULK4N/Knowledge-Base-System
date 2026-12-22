using Microsoft.Extensions.DependencyInjection;
using ProjectModule.Shared;

namespace ProjectModule.Application;

public static class InjectionSetup
{
    public static IServiceCollection RegisterProjectModuleApplication(this IServiceCollection services)
    {
        services.AddScoped<SandboxProjects>();
        services.AddScoped<ISandboxSessionValidator>(provider => provider.GetRequiredService<SandboxProjects>());
        return services;
    }
}
