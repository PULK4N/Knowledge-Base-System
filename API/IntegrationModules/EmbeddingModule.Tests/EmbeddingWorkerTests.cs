using System.Collections.Immutable;
using System.Net;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SharedModule.DistributedMessaging.Projections;
using Xunit;

namespace EmbeddingModule.Tests;

public sealed class EmbeddingWorkerTests
{
    private static readonly List<PendingEmbeddingOwner> Owners =
        Enumerable.Range(0, 3)
            .Select(
                index => new PendingEmbeddingOwner(
                    $"Projector{index}",
                    "skills-state-machine",
                    AggregateId.FromDatabaseGuid(Guid.NewGuid())
                )
            )
            .ToList();

    private readonly RecordingOutbox _outbox = new();
    private readonly FakeModel _model = new();
    private readonly FakeCache _cache = new();

    [Fact]
    public async Task Every_waiting_aggregate_is_embedded_and_its_projector_requested()
    {
        await RunOnce();

        Assert.Equal(Owners.Select(owner => $"text of {owner.ProjectorName}"), _model.Inputs);
        Assert.Equal(3, _cache.Count);
        Assert.Equal(Owners.Select(owner => owner.AggregateId), _outbox.Written.Select(AggregateOf));
        Assert.Equal(
            Owners.Select(owner => owner.ProjectorName),
            _outbox.Written.Select(
                payload => Assert.Single(((ProjectionRefreshRequested)payload.EventData).ProjectorNames)
            )
        );
        Assert.All(
            _outbox.Written,
            payload => Assert.Equal("skills-state-machine", payload.EventExecutionInfo.StateMachineId)
        );
    }

    [Theory]
    [InlineData(null, 0, 1)]
    [InlineData(HttpStatusCode.BadRequest, 2, 3)]
    public async Task An_unreachable_model_ends_the_run_and_a_refused_text_skips_only_its_aggregate(
        HttpStatusCode? statusCode,
        int expectedRequests,
        int expectedModelCalls
    )
    {
        _model.FailFirstCallWith = new HttpRequestException("failed", null, statusCode);

        await RunOnce();

        Assert.Equal(expectedRequests, _outbox.Written.Count);
        Assert.Equal(expectedModelCalls, _model.Calls);
        Assert.DoesNotContain(Owners[0].AggregateId, _outbox.Written.Select(AggregateOf));
    }

    private static AggregateId AggregateOf(EventPayload payload) => payload.EventExecutionInfo.AggregateId;

    private async Task RunOnce()
    {
        var options = new EmbeddingOptions { BaseUrl = new Uri("http://localhost") };
        var pending = new FakePendingEmbeddings();
        await using var services = new ServiceCollection()
            .AddSingleton(options)
            .AddSingleton<IPendingEmbeddingRepository>(pending)
            .AddSingleton<IProjectionEmbeddingCache>(_cache)
            .AddSingleton<ITextEmbeddingGenerator>(_model)
            .AddSingleton<IOutbox>(_outbox)
            .AddScoped<CachedProjectionEmbeddingGenerator>()
            .AddScoped<PendingEmbeddingProcessor>()
            .BuildServiceProvider();
        using var worker = new EmbeddingWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System,
            options,
            NullLogger<EmbeddingWorker>.Instance
        );

        // Every fake completes synchronously, so the first run ends before StartAsync returns.
        await worker.StartAsync(CancellationToken.None);
        await worker.StopAsync(CancellationToken.None);
    }

    private sealed class FakePendingEmbeddings : IPendingEmbeddingRepository
    {
        public Task Replace(PendingEmbeddingBatch batch, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<List<PendingEmbeddingOwner>> ReadOwners(CancellationToken cancellationToken) =>
            Task.FromResult(Owners);

        public Task<List<string>> ReadTexts(PendingEmbeddingOwner owner, CancellationToken cancellationToken) =>
            Task.FromResult(new List<string> { $"text of {owner.ProjectorName}" });
    }

    private sealed class FakeModel : ITextEmbeddingGenerator
    {
        public Exception? FailFirstCallWith { get; set; }
        public int Calls { get; private set; }
        public List<string> Inputs { get; } = [];

        public Task<IReadOnlyList<ImmutableArray<float>>> Generate(
            IReadOnlyList<string> inputs,
            CancellationToken cancellationToken = default
        )
        {
            Calls++;
            if (Calls == 1 && FailFirstCallWith is not null)
                return Task.FromException<IReadOnlyList<ImmutableArray<float>>>(FailFirstCallWith);

            Inputs.AddRange(inputs);
            return Task.FromResult<IReadOnlyList<ImmutableArray<float>>>(
                inputs.Select(_ => ImmutableArray.Create(1f, 2f)).ToList()
            );
        }
    }

    private sealed class FakeCache : IProjectionEmbeddingCache
    {
        private readonly Dictionary<string, ImmutableArray<float>> _items = [];

        public int Count => _items.Count;

        public Task<IReadOnlyDictionary<string, ImmutableArray<float>>> Get(
            List<string> textHashes,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyDictionary<string, ImmutableArray<float>>>(_items);

        public Task Add(List<CachedEmbedding> embeddings, CancellationToken cancellationToken = default)
        {
            foreach (var embedding in embeddings)
                _items.Add(embedding.TextHash, embedding.Embedding);

            return Task.CompletedTask;
        }
    }

    private sealed class RecordingOutbox : IOutbox
    {
        public List<EventPayload> Written { get; } = [];

        public Task Write(Dictionary<AggregateId, StateInfo> stateInfos)
        {
            Written.AddRange(stateInfos.Values.SelectMany(stateInfo => stateInfo.LastExecutedPayloads));
            return Task.CompletedTask;
        }

        public Task<MessagePayload?> ReadNext(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task UpdateCompleted(long id) => throw new NotSupportedException();

        public Task UpdateFailed(long id, string error) => throw new NotSupportedException();
    }
}
