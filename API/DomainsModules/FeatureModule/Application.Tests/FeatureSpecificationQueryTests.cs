using ActionModule.Shared.Models;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using FeatureModule.Application.Queries;
using FeatureModule.Domain.Events;
using FeatureModule.Domain.Models;
using UUIDNext;

namespace FeatureModule.Application.Tests;

public sealed class FeatureSpecificationQueryTests
{
    private static readonly AggregateId FeatureId = AggregateId.FromDatabaseGuid(Guid.NewGuid());
    private static readonly AggregateId MemoryId = AggregateId.FromDatabaseGuid(SharedModule.Constants.MemoryAggregateIds.User);
    private static readonly FeaturePlanId PlanId = FeaturePlanId.FromDatabaseGuid(Guid.NewGuid());
    private static readonly RequirementId Linked = RequirementId.FromDatabaseGuid(Guid.NewGuid());
    private static readonly RequirementId Loose = RequirementId.FromDatabaseGuid(Guid.NewGuid());
    private static readonly DefinitionOfDoneId Dod = DefinitionOfDoneId.FromDatabaseGuid(Guid.NewGuid());
    private static readonly ScriptId Script = ScriptId.FromDatabaseGuid(Guid.NewGuid());

    private static readonly Executor Agent = new() { Id = EventExecutor.FromDatabaseGuid(Guid.NewGuid()) };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Lists_give_labels_first_lines_and_missing_links(bool onPlan)
    {
        var store = Store(onPlan);
        var planId = onPlan ? PlanId.Value : (Guid?)null;

        var requirements = await new ListFeatureRequirementsQuery(store.CreateHandler())
            { FeatureId = FeatureId.Value, PlanId = planId }.Execute(Agent);
        var dods = await new ListFeatureDefinitionsOfDoneQuery(store.CreateHandler())
            { FeatureId = FeatureId.Value, PlanId = planId }.Execute(Agent);
        var scripts = await new ListFeatureScriptsQuery(store.CreateHandler())
            { FeatureId = FeatureId.Value, PlanId = planId }.Execute(Agent);

        Assert.Equal([("FR1", "Exports notes", 0), ("FR2", "Loose", 1)],
            requirements.Select(item => (item.Label, item.Summary, item.Warnings.Count)));
        Assert.Equal(["has no definition of done"], requirements[1].Warnings);
        var dod = Assert.Single(dods);
        Assert.Equal(("DOD-1", "Notes are exported", DefinitionOfDoneState.NotConfirmed), (dod.Label, dod.Summary, dod.State));
        Assert.Empty(dod.Warnings);
        Assert.Equal(("e2e/a.spec.ts", 0), (Assert.Single(scripts).Path, scripts[0].Warnings.Count));
    }

    [Fact]
    public async Task Gets_return_whole_items_in_the_order_asked_and_skip_unknown_ids()
    {
        var store = Store(true);

        var requirements = await new GetFeatureRequirementsQuery(store.CreateHandler())
        {
            FeatureId = FeatureId.Value, PlanId = PlanId.Value, Ids = [Loose.Value, Guid.NewGuid(), Linked.Value]
        }.Execute(Agent);
        var dod = Assert.Single(await new GetFeatureDefinitionsOfDoneQuery(store.CreateHandler())
        {
            FeatureId = FeatureId.Value, PlanId = PlanId.Value, Ids = [Dod.Value]
        }.Execute(Agent));
        var script = Assert.Single(await new GetFeatureScriptsQuery(store.CreateHandler())
        {
            FeatureId = FeatureId.Value, PlanId = PlanId.Value, Ids = [Script.Value]
        }.Execute(Agent));

        Assert.Equal(["FR2", "FR1"], requirements.Select(item => item.Label));
        Assert.Equal("Exports notes\nAs Markdown.", requirements[1].Description);
        Assert.Equal([Linked.Value], dod.RequirementIds);
        Assert.Equal("test()", script.SnapshotContent);
        Assert.Equal([Dod.Value], script.DefinitionOfDoneIds);
        Assert.NotNull(script.SnapshotUpdatedAt);
    }

    [Fact]
    public async Task An_unknown_plan_gives_empty_lists()
    {
        var items = await new ListFeatureRequirementsQuery(Store(true).CreateHandler())
            { FeatureId = FeatureId.Value, PlanId = Guid.NewGuid() }.Execute(Agent);

        Assert.Empty(items);
    }

    private static FeatureCommandEventStore Store(bool onPlan)
    {
        DatabaseFriendlyGuidGenerator.SetDefaultGuidGenerationDatabase(Database.SqlServer);
        var scope = onPlan ? PlanId : (FeaturePlanId?)null;
        List<IEvent> history =
        [
            new FeaturePlanAddedV4(PlanId, "Plan", "", FeaturePlanContentType.Markdown, "", FeaturePlanStatus.InProgress,
                "feature/plan", "", null, Guid.Empty, MemoryId),
            new FeatureRequirementsAddedV2(scope, [
                new(Linked, RequirementType.Functional, 1, "Exports notes\nAs Markdown.", "FR1", "", ""),
                new(Loose, RequirementType.Functional, 2, "Loose", "FR2", "", "")], Guid.Empty, MemoryId),
            new FeatureDefinitionsOfDoneAddedV1(scope, [new(Dod, 1, "Notes are exported", [Linked])], Guid.Empty, MemoryId),
            new FeatureScriptsAddedV1(scope, [new(Script, "e2e/a.spec.ts", [Dod])], Guid.Empty, MemoryId),
            new FeatureScriptSnapshotsSetV1(scope, [new(Script, "test()")], Guid.Empty, MemoryId)
        ];
        return new FeatureCommandEventStore(FeatureId, [.. history]);
    }
}
