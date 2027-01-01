using EventSourcing.Shared.Models;
using HookModule.Application.Running;

namespace HookModule.Application.Tests;

public sealed class HookJsonTests
{
    private enum Status { Running }
    private readonly record struct Topic(string Name);
    private sealed record TopicCreated(Topic Name);
    private sealed record Child(AggregateId Id, AggregateId? Parent, Status Status);

    [Fact]
    public void IdRecordsBecomePlainTextAlsoAsDictionaryKeys()
    {
        var id = Guid.NewGuid();
        var state = new Dictionary<AggregateId, Child> { [new(id)] = new(new(id), null, Status.Running) };

        Assert.Equal(
            "{\"ID\":{\"Id\":\"ID\",\"Parent\":null,\"Status\":\"Running\"}}".Replace("ID", id.ToString()),
            HookJson.Value(state)!.ToJsonString());
    }

    [Fact]
    public void NamesBecomePlainTextButAnEventWithOnePropertyStaysAnObject()
    {
        Assert.Equal("""{"net":1}""", HookJson.Value(new Dictionary<Topic, int> { [new("net")] = 1 })!.ToJsonString());
        Assert.Equal("""{"Name":"net"}""", HookJson.Value(new TopicCreated(new("net")))!.ToJsonString());
    }
}
