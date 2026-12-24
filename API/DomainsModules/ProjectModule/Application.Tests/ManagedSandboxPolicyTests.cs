using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using ProjectModule.Application.Commands;
using ProjectModule.Application.Models;
using ProjectModule.Application.Queries;
using ProjectModule.Shared;

namespace ProjectModule.Application.Tests;

public sealed partial class ProjectCommandTests
{
    [Theory]
    [InlineData("/other")]
    [InlineData("/workspace")]
    [InlineData("")]
    public async Task Managed_policies_follow_the_claim_even_with_a_conflicting_or_missing_path(string path)
    {
        var store = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(store);
        await CreateSandboxProject(handler, "Other", "/other");
        var policies = new StubPolicyText();
        policies.AgentFamilies.Add("codex");
        foreach (var name in new List<string> { "First project", "Second project" })
        {
            var repository = $"/repo/{name.Replace(' ', '-')}";
            var project = await CreateSandboxProject(handler, name, repository);
            var agent = await CreateAgent(handler, name.Replace(' ', '-'));
            await ExecuteAsAdministrator(new SetSandboxCoordinatorCommand(handler)
            {
                ProjectId = project.Value, CoordinatorAgentId = agent.Value
            });
            var sandbox = Assert.IsType<SandboxAddedCommandResult>(await ExecuteAsAdministrator(new AddSandboxCommand(handler)
            {
                ProjectId = project.Value, AgentId = agent.Value, AgentCli = AgentCli.Codex, RepositoryPath = repository
            })).SandboxId;
            policies.Projects[project] = new(name, []);
            var managed = new Executor
            {
                Id = Executor.Id,
                SandboxSession = new SandboxSession(new ProjectId(project.Value), new SandboxId(sandbox))
            };

            var result = await new GetPoliciesByRepositoryQuery(
                CreateCalculator(), store, policies, policies,
                new StubPolicyProjectSummaryRepository(), new StubSkillSummaryRepository())
            {
                RepositoryPath = path,
                AgentFamily = "codex"
            }.Execute(managed);
            var byRepository = await new GetPolicyProjectByRepositoryQuery(CreateCalculator(), store, new StubSkillSummaryRepository())
            {
                RepositoryPath = path
            }.Execute(managed);

            Assert.Equal("# Tools\n\n" + name, result.Policies);
            Assert.Equal(project, policies.LastProjectId);
            Assert.Equal(repository, result.RepositoryPath);
            Assert.Equal(name, byRepository?.ProjectName);
        }
    }

    [Fact]
    public async Task A_key_whose_sandbox_was_removed_gets_no_policies()
    {
        var store = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(store);
        var project = await CreateSandboxProject(handler, "Project", "/repo/one");
        var managed = new Executor
        {
            Id = Executor.Id,
            SandboxSession = new SandboxSession(new ProjectId(project.Value), new SandboxId(Guid.NewGuid()))
        };
        var policies = new StubPolicyText();
        policies.AgentFamilies.Add("codex");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new GetPoliciesByRepositoryQuery(
            CreateCalculator(), store, policies, policies,
            new StubPolicyProjectSummaryRepository(), new StubSkillSummaryRepository())
        {
            RepositoryPath = "/repo/one",
            AgentFamily = "codex"
        }.Execute(managed));
    }
}
