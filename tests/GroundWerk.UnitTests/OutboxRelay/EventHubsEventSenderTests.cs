using GroundWerk.UnitTests.Fakes;
using GroundWerk.Workers.OutboxRelay.Sending;

namespace GroundWerk.UnitTests.OutboxRelay;

public class EventHubsEventSenderTests
{
    [Fact]
    public async Task SendsTheEventOnItsOwnWithTheOrganizationAsPartitionKeyAndTheEventIdAsMessageId()
    {
        var producer = new FakeEventHubProducerClient();
        var outboxEvent = OutboxEvents.Numbered(7);

        await new EventHubsEventSender(producer).SendAsync(outboxEvent, TestContext.Current.CancellationToken);

        var (events, options) = Assert.Single(producer.Sends);
        var eventData = Assert.Single(events);
        Assert.Equal("107", options?.PartitionKey);
        Assert.Equal(outboxEvent.EventId.ToString(), eventData.MessageId);
        Assert.Equal(outboxEvent.Body, eventData.EventBody.ToString());
        Assert.Equal("application/json", eventData.ContentType);
        Assert.Equal("organization.created.v1", eventData.Properties["type"]);
    }

    [Fact]
    public async Task RejectsAMissingEvent()
    {
        var sender = new EventHubsEventSender(new FakeEventHubProducerClient());

        await Assert.ThrowsAsync<ArgumentNullException>(() => sender.SendAsync(null!, TestContext.Current.CancellationToken));
    }
}
