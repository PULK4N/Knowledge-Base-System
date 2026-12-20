using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using ProjectModule.Application.Commands;
using ProjectModule.Application.Queries;
using ProjectModule.Shared;

namespace ProjectModule.Application.Tests;

public sealed partial class ProjectCommandTests
{
    [Theory]
    [InlineData("/other")]
    [InlineData("")]
    public async Task Managed_policies_follow_the_claim_even_with_a_conflicting_or_missing_path(string path)
    {
        var store = new CapturingEventStoreWithOutbox();
        await ExecuteAsUser(new CreateProjectCommand(CreateHandler(store))
        {
            ProjectName = "Other",
            ProjectDescription = "Other project",
            RepositoryPaths = ["/other"]
        });
        var policies = new StubPolicyText();
        policies.AgentFamilies.Add("codex");
        foreach (var name in new List<string> { "First project", "Second project" })
        {
            var project = AggregateId.New();
            policies.Projects[project] = new(name, []);
            var agent = new Executor
            {
                Id = Executor.Id,
                SandboxSession = new SandboxSession(new ProjectId(project.Value), new SandboxId(Guid.NewGuid()))
            };

            var result = await new GetPoliciesByRepositoryQuery(
                CreateCalculator(), store, policies, policies,
                new StubPolicyProjectSummaryRepository(), new StubSkillSummaryRepository())
            {
                RepositoryPath = path,
                AgentFamily = "codex"
            }.Execute(agent);

            Assert.Equal(name, result.Policies);
            Assert.Equal(project, policies.LastProjectId);
        }
    }
}
