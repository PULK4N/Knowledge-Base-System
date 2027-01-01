using System.Net;
using System.Text.Json.Nodes;
using HookModule.Application.DTOs;
using HookModule.Application.Running;
using Microsoft.Extensions.Logging;

namespace HookModule.Application.Tests;

public sealed class LuaHookRunnerTests
{
    private readonly LuaHookTestWorld _world = new();

    [Fact]
    public async Task AScriptReadsItsValuesAndSendsARequest()
    {
        _world.Respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
            { Content = new StringContent("ok"), Headers = { { "X-Reply", "yes" } } });

        var result = await Run("""
            local res = http.request({
              method = "post", url = config.url, headers = { ["X-Token"] = "t" },
              json = { text = event.data.Response, count = 2, list = { "a", "b" }, open = state.Open }
            })
            log.info("status", res.status, res.body, res.headers["x-reply"])
            log.warning({ a = 1 })
            """, """{ "id": "1:2", "data": { "Response": "Done" } }""", """{ "Open": true }""");

        Assert.True(result.Succeeded, result.Error);
        var request = Assert.Single(_world.Requests);
        Assert.Equal(("POST", "https://example.test/hook", "application/json", "t"),
            (request.Method, request.Url, request.ContentType, request.Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "text": "Done", "count": 2, "list": ["a", "b"], "open": true }"""),
            JsonNode.Parse(request.Body)));
        Assert.Equal([new("info", "status 201 ok yes"), new("warning", """{"a":1}""")], result.Log);
        Assert.Equal((LogLevel.Information, "Lua hook Notify for event 1:2: status 201 ok yes"), _world.Logged[0]);
        Assert.Equal(LogLevel.Warning, _world.Logged[1].Level);
    }

    [Theory]
    [InlineData("error('Slack returned 500')", "Slack returned 500")]
    [InlineData("http.request({ url = 'file:///etc/passwd' })", "full http or https address")]
    [InlineData("http.request('https://example.test')", "needs a table")]
    [InlineData("http.request({ url = config.url, json = {}, body = 'x' })", "not both")]
    [InlineData("local t = {} t.t = t http.request({ url = config.url, json = t })", "contains itself")]
    [InlineData("io.open('/etc/passwd')", "nil value")]
    [InlineData("os.getenv('HOME')", "nil value")]
    [InlineData("load('return 1')()", "nil value")]
    public async Task AFailingScriptGivesItsReason(string script, string expected)
    {
        var result = await Run(script);

        Assert.False(result.Succeeded);
        Assert.Contains(expected, result.Error);
        Assert.Empty(_world.Requests);
    }

    [Fact]
    public async Task AFailedConnectionNamesTheHostButNotTheSecretAddress()
    {
        _world.Respond = _ => throw new HttpRequestException("Connection refused");

        var result = await Run("http.request({ url = config.url })");

        Assert.Contains("example.test failed: Connection refused", result.Error);
        Assert.DoesNotContain("/hook", result.Error);
    }

    [Theory]
    [InlineData("while true do end")]
    [InlineData("http.request({ url = config.url })")]
    public async Task ARunStopsAtTheTimeLimitWhetherItLoopsOrWaits(string script)
    {
        _world.Options.Timeout = TimeSpan.FromMilliseconds(200);
        _world.Respond = async cancellationToken =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage();
        };

        var result = await Run(script);

        Assert.Contains("ran longer than 0.2 seconds", result.Error);
    }

    [Fact]
    public async Task ZeroMeansNoTimeLimit()
    {
        _world.Options.Timeout = TimeSpan.Zero;
        _world.Respond = async cancellationToken =>
        {
            await Task.Delay(300, cancellationToken);
            return new HttpResponseMessage();
        };

        Assert.True((await Run("for i = 1, 100000 do end http.request({ url = config.url })")).Succeeded);
    }

    [Theory]
    [InlineData("function run(event, state, config) end", null)]
    [InlineData("local x = 1", "must define a function named run")]
    [InlineData("function run( end", "does not compile")]
    [InlineData("while true do end", "ran longer")]
    public void AScriptIsCheckedBeforeItIsSaved(string script, string? expected)
    {
        var problem = LuaHookRunner.Problem(script);

        if (expected is null)
            Assert.Null(problem);
        else
            Assert.Contains(expected, problem);
    }

    private Task<LuaHookRunResult> Run(string body, string eventJson = "{}", string stateJson = "{}") =>
        _world.Runner.Run("Notify", $"function run(event, state, config)\n{body}\nend",
            JsonNode.Parse(eventJson), JsonNode.Parse(stateJson), CancellationToken.None);
}
