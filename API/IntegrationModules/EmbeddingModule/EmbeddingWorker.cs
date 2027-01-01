using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EmbeddingModule;

/// <summary>
/// Embeds waiting texts at startup and then once per interval, so the model is loaded for one
/// short run instead of after every change.
/// </summary>
public sealed class EmbeddingWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    EmbeddingOptions options,
    ILogger<EmbeddingWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.ProcessingInterval, clock);
        do
        {
            try
            {
                await ProcessWaitingTexts(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogError(error, "Unable to read the texts that wait for an embedding.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessWaitingTexts(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var owners = await scope.ServiceProvider
            .GetRequiredService<IPendingEmbeddingRepository>()
            .ReadOwners(stoppingToken);

        foreach (var owner in owners)
        {
            stoppingToken.ThrowIfCancellationRequested();
            try
            {
                // Isolate each aggregate so one failed write cannot affect the others.
                await using var ownerScope = scopes.CreateAsyncScope();
                await ownerScope.ServiceProvider
                    .GetRequiredService<PendingEmbeddingProcessor>()
                    .Process(owner, stoppingToken);
            }
            catch (Exception error) when (IsModelUnreachable(error) && !stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(
                    error, "The embedding model is not reachable. The waiting texts stay for the next run.");
                return;
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(
                    error,
                    "Unable to embed the texts of {ProjectorName} for aggregate {AggregateId}.",
                    owner.ProjectorName,
                    owner.AggregateId.Value);
            }
        }
    }

    /// <summary>A response with an error status concerns one request, so the other texts can still work.</summary>
    private static bool IsModelUnreachable(Exception error) =>
        error is HttpRequestException { StatusCode: null } or TaskCanceledException;
}
