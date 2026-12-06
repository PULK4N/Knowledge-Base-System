using ProjectModule.Application.HostActions;

namespace ProjectModule.Application.Tests;

public sealed class HostActionScriptEngineTests
{
    private const string Schema = """
        { "type": "object", "properties": { "message": { "type": "string", "maxLength": 20 } },
          "required": ["message"], "additionalProperties": false }
        """;

    private static readonly HostActionContext LinuxContext = new(
        "linux", "/repo/one", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "commit");

    [Fact]
    public void Build_ReturnsTheShellAndScriptWithQuotedArguments()
    {
        var build = HostActionScriptEngine.Build(Schema, """
            function build(args, ctx)
              return { shell = "bash", script = "git commit -m " .. quote_bash(args.message) .. " # " .. ctx.actionName }
            end
            """, """{ "message": "it's done" }""", LinuxContext);

        Assert.True(build.IsAccepted);
        Assert.Equal("bash", build.Shell);
        Assert.Equal("git commit -m 'it'\\''s done' # commit", build.Script);
    }

    [Theory]
    [InlineData("""{ "message": 5 }""", "do not match the action's schema")]
    [InlineData("""{ "message": "a very very long commit message" }""", "do not match the action's schema")]
    [InlineData("""{ }""", "do not match the action's schema")]
    [InlineData("""not json""", "not valid JSON")]
    public void Build_RejectsArgumentsTheSchemaDoesNotAllow(string args, string expected)
    {
        var build = HostActionScriptEngine.Build(Schema, "function build(args, ctx) return { shell = 'bash', script = 'x' } end",
            args, LinuxContext);

        Assert.False(build.IsAccepted);
        Assert.Contains(expected, build.RejectionReason);
    }

    [Theory]
    [InlineData("return nil, 'Message must be one line'", "Message must be one line")]
    [InlineData("return nil", "turned the request down")]
    [InlineData("return { shell = 'cmd', script = 'dir' }", "bash\" or \"pwsh")]
    [InlineData("return { shell = 'bash', script = '' }", "non-empty script")]
    [InlineData("return 'text'", "must return a table")]
    [InlineData("while true do end", "longer than one second")]
    [InlineData("error('boom')", "boom")]
    [InlineData("return { shell = 'bash', script = io.read() }", "failed")]
    [InlineData("return { shell = 'bash', script = os.getenv('HOME') }", "failed")]
    public void Build_RejectsWhatTheScriptTurnsDownOrCannotRun(string body, string expected)
    {
        var build = HostActionScriptEngine.Build(Schema, $"function build(args, ctx) {body} end",
            """{ "message": "hi" }""", LinuxContext);

        Assert.False(build.IsAccepted);
        Assert.Contains(expected, build.RejectionReason);
    }

    [Theory]
    [InlineData(@"C:\src\repo", "windows")]
    [InlineData(@"\\server\share\repo", "windows")]
    [InlineData("/home/user/repo", "linux")]
    public void OsFromPath_TellsWindowsPathsApart(string path, string expected) =>
        Assert.Equal(expected, HostActionContext.OsFromPath(path));

    [Fact]
    public void QuotePwsh_DoublesSingleQuotes() =>
        Assert.Equal("'it''s'", HostActionScriptEngine.QuotePwsh("it's"));

    [Fact]
    public void Template_FillsKnownPlaceholdersAndShowsNaForMissingValues() =>
        Assert.Equal(
            "build abc failed, exit n/a, see {other}",
            HostActionTemplate.Render("{actionName} {actionId} {status}, exit {exitCode}, see {other}",
                new Dictionary<string, string?>
                {
                    ["actionName"] = "build", ["actionId"] = "abc", ["status"] = "failed", ["exitCode"] = null
                })
        );
}
