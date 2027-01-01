using EventSourcing.Core.Interfaces;
using SharedModule.DistributedMessaging.Queues;

namespace OutboxProcessingModule.Application;

/// <summary>
/// The queues the broker must hold, derived from the state machine definitions.
/// Every state machine gets a hooks queue; only those that declare projections
/// get a projections queue.
/// </summary>
public sealed class ProvisionedQueueProvider(
    IStateMachineDefinitionProvider _definitions
)
{
    public List<ProvisionedQueue> GetAll()
    {
        var queues = new List<ProvisionedQueue>();

        foreach (var definition in _definitions.GetAll())
        {
            var declaresProjections =
                definition.Projections.Count > 0
                || definition.Events.Values.Any(
                    eventDefinition => eventDefinition.Projections.Count > 0);

            if (declaresProjections)
                queues.Add(new ProvisionedQueue(
                    definition.Id, DeliveryRole.Projections));

            // Administrators can link a Lua hook to any event, so the YAML cannot tell who needs this queue.
            queues.Add(new ProvisionedQueue(definition.Id, DeliveryRole.Hooks));
        }

        return queues;
    }
}
