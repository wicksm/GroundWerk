namespace GroundWerk.Workers.OutboxRelay.Outbox;

/// <summary>The outbox's unsent events, which OutboxRelay reads and marks sent.</summary>
public interface IOutboxStore
{
    /// <summary>Reads up to <paramref name="count"/> unsent events, oldest first.</summary>
    Task<IReadOnlyList<OutboxEvent>> ReadUnsentAsync(int count, CancellationToken cancellationToken);

    /// <summary>Marks an event sent, so no later poll reads it.</summary>
    Task MarkSentAsync(Guid eventId, CancellationToken cancellationToken);
}
