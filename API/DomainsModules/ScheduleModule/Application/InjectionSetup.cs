using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ScheduleModule.Application;

public static class InjectionSetup
{
    public static IServiceCollection RegisterScheduleModuleApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<Schedules>();
        services.AddScoped<ScheduleRunner>();
        services.AddHostedService<ScheduleWorker>();
        return services;
    }
}
