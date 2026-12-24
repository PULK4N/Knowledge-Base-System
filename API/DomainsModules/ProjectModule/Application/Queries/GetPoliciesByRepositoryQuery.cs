using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Domain;
using ProjectModule.Application.Models;
using PolicyModule.Interfaces;
using ProjectModule.Persistence.Interfaces;
using SharedModule.Constants;
using SharedModule.Exceptions;
using SkillsModule.Persistence.Interfaces;

namespace ProjectModule.Application.Queries;

public sealed class GetPoliciesByRepositoryQuery(
    StateCalculator stateCalculator,
    IEventStore eventStore,
    IProjectPolicyTextRepository projectPolicyTextRepository,
    ISessionPolicyTextService sessionPolicyTextService,
    IPolicyProjectSummaryRepository projectSummaryRepository,
    ISkillSummaryRepository skillSummaryRepository
) : ProjectQuery<GetPoliciesByRepositoryResult>(stateCalculator, eventStore)
{
    public required string RepositoryPath { get; set; }

    /// <summary>
    /// The agent family the policies are compiled for, such as "claude" or
    /// "codex". Required because this query exists to bootstrap an agent
    /// session, so the text must carry the block for the agent that will act.
    /// </summary>
    public required string AgentFamily { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(
            (executor.SandboxSession is not null || !string.IsNullOrWhiteSpace(RepositoryPath))
            && !string.IsNullOrWhiteSpace(AgentFamily)
        );

    protected override async Task<GetPoliciesByRepositoryResult> ExecuteInternal(
        Executor executor
    )
    {
        RepositoryPath = await RepositoryPathOf(executor, RepositoryPath);
        var project = await FindProjectByRepository();

        if (project is not { } projectAggregateId)
            return GetPoliciesByRepositoryResult.MappingRequired(
                RepositoryPath,
                (await projectSummaryRepository.List())
                    .Select(
                        project => new ProjectRepositoryOption(
                            project.ProjectId,
                            project.ProjectName,
                            project.RepositoryPaths
                        )
                    )
                    .ToList()
            );

        if (!await sessionPolicyTextService.AgentFamilyExists(AgentFamily))
            return GetPoliciesByRepositoryResult.AgentFamilyNotFound(
                RepositoryPath,
                AgentFamily
            );

        var projectText = await projectPolicyTextRepository.Get(
            projectAggregateId
        )
            ?? throw await CreateNotFoundException();
        var sessionText = await sessionPolicyTextService.Get(
            AgentFamily,
            projectText.TopicNames
                .Select(topicName => new TopicName(topicName))
                .ToList()
        );
        var projectSkills = await skillSummaryRepository.GetUseScenarios(
            await projectSummaryRepository.GetSkillIds(projectAggregateId.Value)
        );
        var policies = string.Join(
            "\n\n",
            new[]
                {
                    ScriptGroups.Expand(sessionText.ToolsTemplate),
                    sessionText.GeneralText,
                    projectText.Text,
                    sessionText.AgentFamilyText
                }
                .Concat(sessionText.TopicTexts)
                .Append(ProjectSkillsTextCompiler.Compile(projectSkills))
                .Where(text => !string.IsNullOrWhiteSpace(text))
        );

        return GetPoliciesByRepositoryResult.Found(
            RepositoryPath,
            policies
        );
    }

    private async Task<AggregateId?> FindProjectByRepository()
    {
        var id = AggregateId.FromDatabaseGuid(StateDataAggregateIds.RepositoryToProjectMap);
        var map = await Replay<RepositoryToProjectMapStateData>(await GetEvents([id]), id);
        return map is not null && map.RepositoryToProjectMap.TryGetValue(RepositoryPath, out var project)
            ? project
            : null;
    }

    private async Task<NotFoundException> CreateNotFoundException() =>
        new($"""
            Policies for repository '{RepositoryPath}' were not found. 
            Create a project for this repository or connect the repository path to the one of the existing projects.
            Existing project names: {string.Join(", ", (await projectSummaryRepository.List()).Select(p => p.ProjectName))}
        """
        );
}
