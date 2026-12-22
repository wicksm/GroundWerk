using System.Text.Json;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Consumer;
using Azure.Messaging.EventHubs.Producer;
using GroundWerk.Contracts.Organizations;
using GroundWerk.Workers.OutboxRelay;
using GroundWerk.Workers.OutboxRelay.Outbox;
using GroundWerk.Workers.OutboxRelay.Sending;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GroundWerk.IntegrationTests.Outbox;

/// <summary>
/// Runs a relay pass, with its Event Hubs sender, against the emulator in a container, and reads the
/// event back from the organizations hub. The outbox is in memory, so this pass sends only its own
/// event and leaves the database's rows to the other tests.
/// </summary>
public class OutboxRelayEventHubsTests(EventHubsFixture eventHubs) : IClassFixture<EventHubsFixture>
{
    [Fact]
    public async Task TheRelaysEventArrivesWithItsIdAsMessageIdTheOrganizationAsPartitionKeyAndItsBody()
    {
        var created = new OrganizationCreated(Guid.CreateVersion7(), 4242, "Example Organization", "Active", new DateTime(2026, 12, 22, 14, 0, 0, DateTimeKind.Utc));
        var body = JsonSerializer.Serialize(created, JsonSerializerOptions.Web);
        var store = new InMemoryOutboxStore(new OutboxEvent(created.EventId, OrganizationCreated.TypeName, created.OrganizationId, body, null, null));
        await using var producer = new EventHubProducerClient(eventHubs.ConnectionString, OutboxRelayPass.EventHubName);
        var pass = new OutboxRelayPass(store, new EventHubsEventSender(producer), Options.Create(new OutboxRelayOptions()), NullLogger<OutboxRelayPass>.Instance);

        var sent = await pass.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, sent);
        Assert.Equal([created.EventId], store.Marked);
        var received = await ReadAsync(created.EventId.ToString());
        Assert.Equal("4242", received.PartitionKey);
        Assert.Equal(body, received.EventBody.ToString());
        Assert.Equal("application/json", received.ContentType);
        Assert.Equal(OrganizationCreated.TypeName, received.Properties["type"]);
        var read = JsonSerializer.Deserialize<OrganizationCreated>(received.EventBody.ToString(), JsonSerializerOptions.Web);
        Assert.Equal(created, read);
    }

    // Reads the hub's one partition from its start until the event with this message ID arrives.
    private async Task<EventData> ReadAsync(string messageId)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        await using var consumer = new EventHubConsumerClient(EventHubConsumerClient.DefaultConsumerGroupName, eventHubs.ConnectionString, EventHubsFixture.HubName);
        var partition = Assert.Single(await consumer.GetPartitionIdsAsync(timeout.Token));

        await foreach (var partitionEvent in consumer.ReadEventsFromPartitionAsync(partition, EventPosition.Earliest, timeout.Token))
        {
            if (partitionEvent.Data?.MessageId == messageId)
            {
                return partitionEvent.Data;
            }
        }

        throw new InvalidOperationException($"No event with message ID {messageId} arrived.");
    }

    private sealed class InMemoryOutboxStore(params OutboxEvent[] events) : IOutboxStore
    {
        public List<Guid> Marked { get; } = [];

        public Task<IReadOnlyList<OutboxEvent>> ReadUnsentAsync(int count, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OutboxEvent>>([.. events.Where(outboxEvent => !Marked.Contains(outboxEvent.EventId)).Take(count)]);

        public Task MarkSentAsync(Guid eventId, CancellationToken cancellationToken)
        {
            Marked.Add(eventId);
            return Task.CompletedTask;
        }
    }
}
