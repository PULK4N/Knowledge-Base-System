using ProjectModule.Shared;
using System.Text.Json;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Consuming;
using SharedModule.DistributedMessaging.Publishing;

namespace SandboxModule.Application.Tests;

/// <summary>Artemis in memory: what is published can be pulled, one in-flight message per queue.</summary>
internal sealed class FakeQueues : IQueuePublisher, IPullQueue
{
    private readonly Dictionary<string, List<string>> _queued = [];
    private readonly Dictionary<string, PulledMessage> _inFlight = [];

    public List<string> Bodies(string queueName) => _queued.GetValueOrDefault(queueName) ?? [];

    public List<AgentQueueMessage> AgentMessages(string queueName) =>
        Bodies(queueName).Select(body => JsonSerializer.Deserialize<AgentQueueMessage>(body, AgentQueueJson.Options)!).ToList();

    /// <summary>Every agent queue message published, to any queue.</summary>
    public List<string> AgentQueues() =>
        _queued.Keys.Where(name => name.StartsWith(AgentQueue.Prefix) || name.StartsWith("knowledge-base.sandbox.runtime."))
            .ToList();

    public Task Send(string queueName, string body, CancellationToken cancellationToken)
    {
        if (!_queued.TryGetValue(queueName, out var bodies))
            _queued[queueName] = bodies = [];
        bodies.Add(body);
        return Task.CompletedTask;
    }

    public Task<PulledMessage?> Pull(string queueName, TimeSpan wait, CancellationToken cancellationToken)
    {
        if (!_inFlight.ContainsKey(queueName) && Bodies(queueName) is [var first, ..])
        {
            _queued[queueName].RemoveAt(0);
            _inFlight[queueName] = new PulledMessage(Guid.NewGuid(), first);
        }
        return Task.FromResult(_inFlight.GetValueOrDefault(queueName));
    }

    public Task<bool> Acknowledge(string queueName, Guid deliveryId, CancellationToken cancellationToken) =>
        Task.FromResult(_inFlight.TryGetValue(queueName, out var message) && message.DeliveryId == deliveryId
            && _inFlight.Remove(queueName));

    public Task<bool> Reject(string queueName, Guid deliveryId, CancellationToken cancellationToken) =>
        Acknowledge(queueName, deliveryId, cancellationToken);
}
