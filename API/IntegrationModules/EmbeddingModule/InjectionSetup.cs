using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EmbeddingModule;

public static class InjectionSetup
{
    public static IServiceCollection RegisterTextEmbeddings(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var baseUrl = configuration[
            $"{EmbeddingOptions.SectionName}:BaseUrl"
        ] ?? "http://localhost:11435";
        var model = configuration[
            $"{EmbeddingOptions.SectionName}:Model"
        ] ?? EmbeddingOptions.DefaultModel;
        var configuredDimensions = configuration[
            $"{EmbeddingOptions.SectionName}:Dimensions"
        ];
        var dimensions = configuredDimensions is null
            ? EmbeddingOptions.DefaultDimensions
            : int.Parse(configuredDimensions);
        var configuredNumGpu = configuration[
            $"{EmbeddingOptions.SectionName}:NumGpu"
        ];
        var numGpu = configuredNumGpu is null
            ? EmbeddingOptions.ForceAllGpuLayers
            : int.Parse(configuredNumGpu);
        var configuredMainGpu = configuration[
            $"{EmbeddingOptions.SectionName}:MainGpu"
        ];
        var mainGpu = configuredMainGpu is null
            ? EmbeddingOptions.DefaultMainGpu
            : int.Parse(configuredMainGpu);
        var configuredNumCtx = configuration[
            $"{EmbeddingOptions.SectionName}:NumCtx"
        ];
        var numCtx = configuredNumCtx is null
            ? EmbeddingOptions.DefaultNumCtx
            : int.Parse(configuredNumCtx);
        var configuredBatchSize = configuration[
            $"{EmbeddingOptions.SectionName}:BatchSize"
        ];
        var batchSize = configuredBatchSize is null
            ? EmbeddingOptions.DefaultBatchSize
            : int.Parse(configuredBatchSize);
        var configuredBatchCharacterLimit = configuration[
            $"{EmbeddingOptions.SectionName}:BatchCharacterLimit"
        ];
        var batchCharacterLimit = configuredBatchCharacterLimit is null
            ? EmbeddingOptions.DefaultBatchCharacterLimit
            : int.Parse(configuredBatchCharacterLimit);
        var configuredKeepAlive = configuration[
            $"{EmbeddingOptions.SectionName}:KeepAlive"
        ];
        var keepAlive = configuredKeepAlive is null
            ? EmbeddingOptions.DefaultKeepAlive
            : TimeSpan.Parse(configuredKeepAlive, CultureInfo.InvariantCulture);
        var configuredProcessingInterval = configuration[
            $"{EmbeddingOptions.SectionName}:ProcessingInterval"
        ];
        var processingInterval = configuredProcessingInterval is null
            ? EmbeddingOptions.DefaultProcessingInterval
            : TimeSpan.Parse(configuredProcessingInterval, CultureInfo.InvariantCulture);
        var options = new EmbeddingOptions
        {
            BaseUrl = new Uri(baseUrl, UriKind.Absolute),
            Model = model,
            Dimensions = dimensions,
            NumGpu = numGpu,
            MainGpu = mainGpu,
            NumCtx = numCtx,
            BatchSize = batchSize,
            BatchCharacterLimit = batchCharacterLimit,
            KeepAlive = keepAlive,
            ProcessingInterval = processingInterval
        };

        services.AddSingleton(options);
        if (IsEnabled(configuration))
        {
            services.AddHttpClient<ITextEmbeddingGenerator, OllamaTextEmbeddingGenerator>(
                client =>
                {
                    client.BaseAddress = options.BaseUrl;
                    client.Timeout = TimeSpan.FromMinutes(10);
                }
            );
        }
        else
        {
            services.AddScoped<ITextEmbeddingGenerator, DisabledTextEmbeddingGenerator>();
        }
        services.AddScoped<IKnowledgeSearch, KnowledgeSearch>();

        return services;
    }

    /// <summary>
    /// Starts the worker that embeds waiting texts, unless embeddings are turned off. The texts
    /// then keep waiting until they are turned on again. It needs the registered outbox.
    /// </summary>
    public static IServiceCollection RegisterEmbeddingWorker(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        if (!IsEnabled(configuration))
            return services;

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<PendingEmbeddingProcessor>();
        services.AddHostedService<EmbeddingWorker>();

        return services;
    }

    private static bool IsEnabled(IConfiguration configuration) =>
        configuration[$"{EmbeddingOptions.SectionName}:Enabled"] is not { } enabled || bool.Parse(enabled);
}
