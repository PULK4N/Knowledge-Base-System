using System.Net.Http.Json;
using System.Text.Json;
using IdentityModule.Shared;
using ProjectModule.Application.Exceptions;
using ProjectModule.Shared;

namespace ProjectModule.Application.Sandboxes;

public sealed class HttpSandboxServer(HttpClient http, SandboxServerOptions options) : ISandboxServer
{
    private sealed record StartedThread(Guid ThreadId);

    private sealed record ServerError(string? Code, string? Message);

    public async Task<Guid> StartThread(SandboxId sandboxId, UserId agentId, CancellationToken cancellationToken)
    {
        using var response = await Post(sandboxId, "/threads", new { agentId = agentId.Value }, cancellationToken);
        var started = await response.Content.ReadFromJsonAsync<StartedThread>(cancellationToken);
        return started is { ThreadId: var threadId } && threadId != Guid.Empty
            ? threadId
            : throw new SandboxRefusedException("The sandbox returned no thread ID.");
    }

    public async Task Send(SandboxId sandboxId, UserId agentId, Guid threadId, string text, bool interrupt,
        CancellationToken cancellationToken)
    {
        using var response = await Post(sandboxId, $"/threads/{threadId:D}/messages",
            new { agentId = agentId.Value, text, interrupt }, cancellationToken);
    }

    public async Task Stop(SandboxId sandboxId, UserId agentId, Guid threadId, CancellationToken cancellationToken)
    {
        using var response = await Post(sandboxId, $"/threads/{threadId:D}/stop",
            new { agentId = agentId.Value }, cancellationToken);
    }

    private async Task<HttpResponseMessage> Post(
        SandboxId sandboxId, string path, object body, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync(options.UrlOf(sandboxId, path), body, cancellationToken);
        }
        catch (HttpRequestException error)
        {
            throw new SandboxUnreachableException("The sandbox could not be reached. Check that its container is running.", error);
        }
        catch (TaskCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SandboxUnreachableException("The sandbox did not answer in time.", error);
        }

        if (response.IsSuccessStatusCode)
            return response;
        using (response)
            throw new SandboxRefusedException(await ReadMessage(response, cancellationToken)
                ?? $"The sandbox refused the request ({(int)response.StatusCode}).");
    }

    private static async Task<string?> ReadMessage(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var error = await response.Content.ReadFromJsonAsync<ServerError>(cancellationToken);
            return string.IsNullOrWhiteSpace(error?.Message) ? null : error.Message;
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
