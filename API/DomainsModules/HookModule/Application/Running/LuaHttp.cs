using System.Text;
using MoonSharp.Interpreter;
using SharedModule.Lua;

namespace HookModule.Application.Running;

/// <summary>The <c>http.request</c> function of a hook. Hooks are administrator configuration, so any address is allowed.</summary>
internal sealed class LuaHttp(HttpClient client, CancellationToken cancellationToken)
{
    public Table CreateTable(Script script) => new(script)
    {
        ["request"] = DynValue.NewCallback((_, arguments) => Request(script, arguments))
    };

    private DynValue Request(Script script, CallbackArguments arguments)
    {
        if (arguments.Count == 0 || arguments[0].Type != DataType.Table)
            throw new ScriptRuntimeException("http.request needs a table such as { method = \"POST\", url = \"https://…\" }.");

        using var request = CreateRequest(arguments[0].Table);
        try
        {
            // Lua calls are synchronous; the run has its own thread, so waiting here blocks nothing else.
            using var response = client.SendAsync(request, cancellationToken).GetAwaiter().GetResult();
            var body = response.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();

            var headers = new Table(script);
            foreach (var header in response.Headers.Concat(response.Content.Headers))
                headers[header.Key.ToLowerInvariant()] = string.Join(", ", header.Value);

            return DynValue.NewTable(new Table(script)
            {
                ["status"] = (int)response.StatusCode,
                ["headers"] = headers,
                ["body"] = body
            });
        }
        catch (HttpRequestException error)
        {
            throw new ScriptRuntimeException($"The request to {request.RequestUri!.Host} failed: {error.Message}");
        }
    }

    private static HttpRequestMessage CreateRequest(Table options)
    {
        var url = options.Get("url");
        if (url.Type != DataType.String || !Uri.TryCreate(url.String, UriKind.Absolute, out var address)
            || address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps)
            throw new ScriptRuntimeException("http.request needs url, a full http or https address.");

        var json = options.Get("json");
        var body = options.Get("body");
        if (json.IsNotNil() && body.IsNotNil())
            throw new ScriptRuntimeException("Give http.request either json or body, not both.");

        var method = options.Get("method");
        var request = new HttpRequestMessage(
            new HttpMethod(method.IsNil() ? "GET" : method.CastToString().ToUpperInvariant()), address);
        if (json.IsNotNil())
            request.Content = new StringContent(
                LuaJson.FromLua(json)?.ToJsonString() ?? "null", Encoding.UTF8, "application/json");
        else if (body.IsNotNil())
            request.Content = new StringContent(body.CastToString(), Encoding.UTF8);

        if (options.Get("headers") is { Type: DataType.Table } headers)
            foreach (var header in headers.Table.Pairs)
                AddHeader(request, header.Key.CastToString(), header.Value.CastToString());
        return request;
    }

    private static void AddHeader(HttpRequestMessage request, string name, string value)
    {
        if (request.Headers.TryAddWithoutValidation(name, value))
            return;
        // Content-Type and similar headers belong to the body.
        if (request.Content is null)
            return;
        request.Content.Headers.Remove(name);
        request.Content.Headers.TryAddWithoutValidation(name, value);
    }
}
