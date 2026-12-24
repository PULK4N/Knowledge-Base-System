using System.Net;
using System.Text;
using IdentityModule.Shared;
using ProjectModule.Application.Exceptions;
using ProjectModule.Application.Sandboxes;
using ProjectModule.Shared;

namespace SandboxModule.Application.Tests;

public sealed class HttpSandboxServerTests
{
    private static readonly SandboxId Sandbox = new(Guid.NewGuid());
    private static readonly UserId Agent = new(Guid.NewGuid());
    private static readonly Guid Thread = Guid.NewGuid();

    [Fact]
    public async Task CallsTheSandboxsOwnServer()
    {
        var sandbox = new StubHandler(HttpStatusCode.OK, $$"""{"threadId":"{{Thread}}"}""");
        var server = Server(sandbox);

        Assert.Equal(Thread, await server.StartThread(Sandbox, Agent, CancellationToken.None));
        await server.Send(Sandbox, Agent, Thread, "hello", true, CancellationToken.None);
        await server.Stop(Sandbox, Agent, Thread, CancellationToken.None);

        var url = $"POST http://kb-sandbox-{Sandbox.Value}:8700/threads";
        Assert.Equal(
            [
                $$"""{{url}} {"agentId":"{{Agent.Value}}"}""",
                $$"""{{url}}/{{Thread}}/messages {"agentId":"{{Agent.Value}}","text":"hello","interrupt":true}""",
                $$"""{{url}}/{{Thread}}/stop {"agentId":"{{Agent.Value}}"}"""
            ],
            sandbox.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, """{"code":"Compacting","message":"Compacting is in progress."}""", "Compacting is in progress.")]
    [InlineData(HttpStatusCode.Forbidden, """{"detail":"No"}""", "The sandbox refused the request (403).")]
    [InlineData(HttpStatusCode.InternalServerError, "Internal Server Error", "The sandbox refused the request (500).")]
    public async Task ARefusalCarriesTheSandboxsMessage(HttpStatusCode status, string body, string expected)
    {
        var error = await Assert.ThrowsAsync<SandboxRefusedException>(() =>
            Server(new StubHandler(status, body)).Stop(Sandbox, Agent, Thread, CancellationToken.None));

        Assert.Equal(expected, error.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ASandboxThatDoesNotAnswerIsUnreachable(bool timesOut)
    {
        var sandbox = new StubHandler(HttpStatusCode.OK, "{}")
        {
            Failure = timesOut ? new TaskCanceledException() : new HttpRequestException("Name does not resolve")
        };

        await Assert.ThrowsAsync<SandboxUnreachableException>(() =>
            Server(sandbox).Stop(Sandbox, Agent, Thread, CancellationToken.None));
    }

    private static HttpSandboxServer Server(StubHandler handler) =>
        new(new HttpClient(handler), new SandboxServerOptions(SandboxServerOptions.DefaultServerUrl));

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        public Exception? Failure { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Failure is not null)
                throw Failure;
            Requests.Add($"{request.Method} {request.RequestUri} {await request.Content!.ReadAsStringAsync(cancellationToken)}");
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, body.StartsWith('{') ? "application/json" : "text/plain")
            };
        }
    }
}
