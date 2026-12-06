using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using ProjectModule.Application.HostActions;
using ProjectModule.Domain;
using ProjectModule.Domain.Models;
using ProjectModule.Shared;

namespace ProjectModule.Application.Tests;

public sealed class SandboxActionsTextCompilerTests
{
    private static readonly ProjectPermissionId Build = new(Guid.NewGuid());
    private static readonly ProjectPermissionId Commit = new(Guid.NewGuid());
    private static readonly Guid AgentId = Guid.NewGuid();

    [Fact]
    public void OnlyTheActionsTheAgentMayRunAreListed()
    {
        var text = SandboxActionsTextCompiler.Compile(Agent(), Project());

        Assert.StartsWith("# Host actions\n", text);
        Assert.Contains("host_action_request", text);
        Assert.Contains("## build\nBuilds the API.\nArguments (JSON Schema): `{\"type\":\"object\"}`", text);
        Assert.DoesNotContain("## commit", text);
    }

    [Fact]
    public void AnAgentWithoutPermittedActionsGetsNoSection()
    {
        var project = Project();
        project.UserPermissions.Clear();

        Assert.Equal(string.Empty, SandboxActionsTextCompiler.Compile(Agent(), project));
    }

    [Fact]
    public void TheAdministratorGetsNoSection() =>
        Assert.Equal(string.Empty, SandboxActionsTextCompiler.Compile(
            new Executor { Id = EventExecutor.FromDatabaseGuid(Guid.NewGuid()), IsAdministrator = true }, Project()));

    private static Executor Agent() => new() { Id = EventExecutor.FromDatabaseGuid(AgentId) };

    private static ProjectStateData Project()
    {
        var project = new ProjectStateData(AggregateId.FromDatabaseGuid(Guid.NewGuid())) { ProjectName = "Project" };
        project.Permissions[Build] = "sandbox.build";
        project.Permissions[Commit] = "sandbox.commit";
        project.UserPermissions[AggregateId.FromDatabaseGuid(AgentId)] = [Build];
        foreach (var (name, permission) in new[] { ("commit", Commit), ("build", Build) })
        {
            var id = new HostActionId(Guid.NewGuid());
            project.HostActions[id] = new HostAction
            {
                Id = id, Name = name, Description = "Builds the API.", ArgsSchema = "{\"type\":\"object\"}",
                PermissionId = permission
            };
        }

        return project;
    }
}
