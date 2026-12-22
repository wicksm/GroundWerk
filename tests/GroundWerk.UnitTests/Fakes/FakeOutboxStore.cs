using System.Diagnostics;
using GroundWerk.Workers.OutboxRelay.Outbox;
using OpenTelemetry;

namespace GroundWerk.UnitTests.Fakes;

/// <summary>
/// An outbox in memory, oldest event first, which writes each read and mark to a log it can share
/// with a FakeEventSender, so a test sees the order of sends and marks.
/// </summary>
internal sealed class FakeOutboxStore(List<string> log, params OutboxEvent[] events) : IOutboxStore
{
    private readonly List<OutboxEvent> unsent = [.. events];

    public FakeOutboxStore(params OutboxEvent[] events)
        : this([], events)
    {
    }

    public List<string> Log { get; } = log;

    /// <summary>Events whose next mark fails, once each.</summary>
    public HashSet<Guid> FailNextMark { get; } = [];

    /// <summary>How many of the next reads fail.</summary>
    public int FailingReads { get; set; }

    public int Reads { get; private set; }

    public List<bool> SuppressedDuringRead { get; } = [];

    public List<bool> SuppressedDuringMark { get; } = [];

    public List<ActivityTraceId?> TraceDuringMark { get; } = [];

    public IReadOnlyList<OutboxEvent> Unsent => unsent;

    public Task<IReadOnlyList<OutboxEvent>> ReadUnsentAsync(int count, CancellationToken cancellationToken)
    {
        Reads++;
        Log.Add("read");
        SuppressedDuringRead.Add(Sdk.SuppressInstrumentation);
        if (FailingReads > 0)
        {
            FailingReads--;
            throw new InvalidOperationException("The outbox can't be read.");
        }

        return Task.FromResult<IReadOnlyList<OutboxEvent>>([.. unsent.Take(count)]);
    }

    public Task MarkSentAsync(Guid eventId, CancellationToken cancellationToken)
    {
        Log.Add($"mark:{eventId}");
        SuppressedDuringMark.Add(Sdk.SuppressInstrumentation);
        TraceDuringMark.Add(Activity.Current?.TraceId);
        if (FailNextMark.Remove(eventId))
        {
            throw new InvalidOperationException("The event can't be marked sent.");
        }

        unsent.RemoveAll(outboxEvent => outboxEvent.EventId == eventId);
        return Task.CompletedTask;
    }
}
