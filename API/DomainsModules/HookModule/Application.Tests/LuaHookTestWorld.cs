using System.Net;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Application.Persistence;
using HookModule.Application.Running;
using HookModule.Domain;
using HookModule.Domain.Tests;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UUIDNext;

namespace HookModule.Application.Tests;

/// <summary>Hooks on an in-memory event store, with HTTP requests answered by the test.</summary>
internal sealed class LuaHookTestWorld : IHttpClientFactory, ILuaHookListRepository, ILogger<LuaHookRunner>
{
    public static readonly Executor Administrator = new() { Id = new(Guid.NewGuid()), IsAdministrator = true };

    static LuaHookTestWorld() => DatabaseFriendlyGuidGenerator.SetDefaultGuidGenerationDatabase(Database.PostgreSql);

    public LuaHookTestWorld()
    {
        Events = new EventCatalog(Stream.Definitions);
        Hooks = new LuaHooks(Stream.Handler, Events);
        Runner = new LuaHookRunner(this, Microsoft.Extensions.Options.Options.Create(Options), this);
    }

    public LuaHookTestStream Stream { get; } = new();
    public HooksOptions Options { get; } = new() { Values = { ["url"] = "https://example.test/hook" } };
    public EventCatalog Events { get; }
    public LuaHooks Hooks { get; }
    public LuaHookRunner Runner { get; }
    public List<(string Method, string Url, string? ContentType, string Body, string? Token)> Requests { get; } = [];
    public List<(LogLevel Level, string Message)> Logged { get; } = [];
    public Func<CancellationToken, Task<HttpResponseMessage>> Respond { get; set; } =
        _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("done") });

    public LuaHookSource Source() =>
        new(this, Hooks, Events, Stream, Stream.Calculator, Runner);

    public HttpClient CreateClient(string name) =>
        new(new Handler(this)) { Timeout = Timeout.InfiniteTimeSpan };

    public async Task<List<LuaHookListItemDto>> List(CancellationToken cancellationToken)
    {
        var items = new List<LuaHookListItemDto>();
        foreach (var id in Stream.Written.Select(payload => payload.EventExecutionInfo.AggregateId).Distinct())
            if (await Hooks.Find(id.Value) is { StateData: LuaHookStateData hook } state)
                items.Add(new(id.Value, hook.Name, hook.EventName, hook.IsEnabled, state.LastUpdateTimestamp));
        return items;
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Logged.Add((logLevel, formatter(state, exception)));
    public bool IsEnabled(LogLevel logLevel) => true;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    private sealed class Handler(LuaHookTestWorld world) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            world.Requests.Add((request.Method.Method, request.RequestUri!.ToString(),
                request.Content?.Headers.ContentType?.MediaType,
                request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken),
                request.Headers.TryGetValues("X-Token", out var token) ? token.Single() : null));
            return await world.Respond(cancellationToken);
        }
    }
}
