using GroundWerk.Workers.OutboxRelay.Outbox;
using GroundWerk.Workers.OutboxRelay.Sending;

namespace GroundWerk.UnitTests.Fakes;

/// <summary>Records each event it's asked to send, in a log it can share with a FakeOutboxStore.</summary>
internal sealed class FakeEventSender(List<string> log) : IEventSender
{
    public List<OutboxEvent> Sent { get; } = [];

    /// <summary>Events whose next send fails, once each.</summary>
    public HashSet<Guid> FailNextSend { get; } = [];

    public Task SendAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken)
    {
        log.Add($"send:{outboxEvent.EventId}");
        if (FailNextSend.Remove(outboxEvent.EventId))
        {
            throw new InvalidOperationException("Event Hubs didn't accept the event.");
        }

        Sent.Add(outboxEvent);
        return Task.CompletedTask;
    }
}
