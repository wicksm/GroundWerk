using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;

namespace GroundWerk.UnitTests.Fakes;

/// <summary>
/// A producer that records what it's asked to send, through the protected constructor the Event Hubs
/// SDK keeps for fakes, so it reaches no event hub.
/// </summary>
internal sealed class FakeEventHubProducerClient : EventHubProducerClient
{
    public List<(IReadOnlyList<EventData> Events, SendEventOptions? Options)> Sends { get; } = [];

    public override Task SendAsync(IEnumerable<EventData> eventBatch, SendEventOptions options, CancellationToken cancellationToken = default)
    {
        Sends.Add(([.. eventBatch], options));
        return Task.CompletedTask;
    }
}
