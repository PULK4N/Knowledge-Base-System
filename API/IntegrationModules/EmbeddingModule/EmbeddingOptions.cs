namespace EmbeddingModule;

public sealed record EmbeddingOptions
{
    public const string SectionName = "Embeddings";
    public const string DefaultModel = "qwen3-embedding:0.6b";
    public const int DefaultDimensions = 1024;
    public const int ForceAllGpuLayers = 999;
    public const int DefaultMainGpu = 0;
    public const int DefaultNumCtx = 4096;
    public const int DefaultBatchSize = 8;
    public const int DefaultBatchCharacterLimit = 16_000;

    public static readonly TimeSpan DefaultKeepAlive = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan DefaultProcessingInterval = TimeSpan.FromMinutes(30);

    public required Uri BaseUrl { get; init; }
    public string Model { get; init; } = DefaultModel;
    public int Dimensions { get; init; } = DefaultDimensions;
    public int NumGpu { get; init; } = ForceAllGpuLayers;
    public int MainGpu { get; init; } = DefaultMainGpu;
    public int NumCtx { get; init; } = DefaultNumCtx;
    public int BatchSize { get; init; } = DefaultBatchSize;
    public int BatchCharacterLimit { get; init; } =
        DefaultBatchCharacterLimit;

    /// <summary>
    /// How long Ollama keeps the model in GPU memory after a call. Every call restarts the time.
    /// </summary>
    public TimeSpan KeepAlive { get; init; } = DefaultKeepAlive;

    /// <summary>How often the texts that wait for an embedding are embedded.</summary>
    public TimeSpan ProcessingInterval { get; init; } = DefaultProcessingInterval;
}
