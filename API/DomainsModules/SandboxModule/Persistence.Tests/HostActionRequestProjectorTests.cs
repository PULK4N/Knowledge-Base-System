using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Domain;
using SandboxModule.Shared;

namespace SandboxModule.Persistence.Tests;

public sealed class HostActionRequestProjectorTests
{
    private static readonly DateTime Earlier = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = new(2026, 12, 1, 11, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task OpenRequestsAreListedForTheGivenRepositoriesOldestFirst()
    {
        await using var context = TestSandboxDbContext.Create();
        var repository = new SandboxRequestRepository(context);
        var newer = Request("/repo/one", Later);
        var older = Request("/repo/one", Earlier);
        var claimed = Request("/repo/two", Earlier.AddMinutes(30), HostActionRequestStatus.Claimed);
        var elsewhere = Request("/repo/three", Earlier);

        await new HostActionRequestProjector(repository).Update(
            [State(newer, 1), State(older, 1), State(claimed, 2), State(elsewhere, 1)]);
        var open = await repository.ListOpen(["/repo/one", "/repo/two"]);

        Assert.Equal([older.Id.Value, claimed.Id.Value, newer.Id.Value], open.Select(request => request.Id));
        var first = open[0];
        Assert.Equal(("build", "bash", "dotnet build", ActionWeight.Heavy, 300d),
            (first.ActionName, first.Shell, first.Script, first.Weight, first.TimeoutSeconds));
        Assert.Equal($".sandbox/build_{older.Id.Value}", first.OutputFolder);
        Assert.Equal(HostActionRequestStatus.Claimed, open[1].Status);
        Assert.NotNull(open[1].RunnerId);
        Assert.Empty(await repository.ListOpen([]));
    }

    [Fact]
    public async Task ACompletedRequestLeavesTheListAndAnOlderStateNeverComesBack()
    {
        await using var context = TestSandboxDbContext.Create();
        var repository = new SandboxRequestRepository(context);
        var projector = new HostActionRequestProjector(repository);
        var request = Request("/repo/one", Earlier);
        var completed = Request("/repo/one", Earlier, HostActionRequestStatus.Completed, request.Id);

        await projector.Update([State(request, 1)]);
        await projector.Update([State(completed, 3)]);
        Assert.Empty(await repository.ListOpen(["/repo/one"]));

        await projector.Update([State(request, 1)]);
        await projector.Update([State(request, 1)]);
        Assert.Empty(await repository.ListOpen(["/repo/one"]));
    }

    private static HostActionRequestStateData Request(
        string repositoryPath,
        DateTime requestedAt,
        HostActionRequestStatus status = HostActionRequestStatus.Requested,
        AggregateId? id = null
    ) =>
        new(id ?? AggregateId.FromDatabaseGuid(Guid.NewGuid()))
        {
            IsCreated = true,
            Status = status,
            ProjectId = new ProjectId(Guid.NewGuid()),
            ActionName = "build",
            Shell = "bash",
            Script = "dotnet build",
            RepositoryPath = repositoryPath,
            AgentId = new UserId(Guid.NewGuid()),
            Weight = ActionWeight.Heavy,
            Timeout = TimeSpan.FromMinutes(5),
            RequestedAt = requestedAt,
            RunnerId = status == HostActionRequestStatus.Requested ? default : new UserId(Guid.NewGuid())
        };

    private static StateInfo State(HostActionRequestStateData request, uint orderNumber)
    {
        var stateInfo = StateInfo.Create(request, "sandbox-request-state-machine", request.Id);
        stateInfo.CurrentOrderNumber = orderNumber;
        return stateInfo;
    }
}
