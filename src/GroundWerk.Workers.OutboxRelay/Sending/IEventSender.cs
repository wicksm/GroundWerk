using GroundWerk.Workers.OutboxRelay.Outbox;

namespace GroundWerk.Workers.OutboxRelay.Sending;

/// <summary>Sends one event, and returns only once it's accepted.</summary>
public interface IEventSender
{
    Task SendAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken);
}
