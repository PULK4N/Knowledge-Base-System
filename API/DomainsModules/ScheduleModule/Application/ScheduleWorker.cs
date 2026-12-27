using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScheduleModule.Domain;
using SharedModule.Constants;

namespace ScheduleModule.Application;

public sealed class ScheduleWorker(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<ScheduleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15), clock);
        do
        {
            try
            {
                await ProcessDueJobs(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogError(error, "Unable to load scheduled jobs.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessDueJobs(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var schedules = scope.ServiceProvider.GetRequiredService<Schedules>();
        var scheduleStateData = await schedules.Read();
        var now = clock.GetUtcNow();
        var dueJobs = scheduleStateData.Jobs.Values
            .Where(scheduledJob => scheduledJob.Status == ScheduleStatus.Enabled && scheduledJob.NextRun <= now)
            .OrderBy(scheduledJob => scheduledJob.NextRun);

        foreach (var scheduledJob in dueJobs)
        {
            stoppingToken.ThrowIfCancellationRequested();
            try
            {
                // Isolate transactions so one failed write cannot affect another job in this pass.
                await using var jobScope = scopes.CreateAsyncScope();
                var runner = jobScope.ServiceProvider.GetRequiredService<ScheduleRunner>();
                await runner.Run(scheduledJob, EventExecutor.FromDatabaseGuid(StateDataAggregateIds.AdministratorAccount),
                    manual: false);
            }
            catch (EventValidationException error)
            {
                logger.LogWarning(error, "Schedule {ScheduleId} could not claim this occurrence.", scheduledJob.Id.Value);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(error, "Unable to dispatch schedule {ScheduleId}.", scheduledJob.Id.Value);
            }
        }
    }
}
