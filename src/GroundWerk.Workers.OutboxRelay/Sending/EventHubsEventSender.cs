using System.Globalization;
using System.Text;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;
using GroundWerk.Workers.OutboxRelay.Outbox;

namespace GroundWerk.Workers.OutboxRelay.Sending;

/// <summary>
/// Sends each event to the producer's event hub on its own, with the organization's ID as the
/// partition key, so one organization's events stay in order, and the event's ID as the message ID,
/// so a consumer can drop a duplicate.
/// </summary>
public sealed class EventHubsEventSender(EventHubProducerClient producer) : IEventSender
{
    /// <summary>The application property that carries the event's type name, such as organization.created.v1.</summary>
    public const string TypeProperty = "type";

    public async Task SendAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(outboxEvent);

        var eventData = new EventData(Encoding.UTF8.GetBytes(outboxEvent.Body))
        {
            MessageId = outboxEvent.EventId.ToString(),
            ContentType = "application/json",
        };
        eventData.Properties[TypeProperty] = outboxEvent.Type;

        var options = new SendEventOptions { PartitionKey = outboxEvent.OrganizationId.ToString(CultureInfo.InvariantCulture) };
        await producer.SendAsync([eventData], options, cancellationToken);
    }
}
