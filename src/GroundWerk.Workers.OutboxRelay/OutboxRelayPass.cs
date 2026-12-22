using System.Diagnostics;
using GroundWerk.Workers.OutboxRelay.Outbox;
using GroundWerk.Workers.OutboxRelay.Sending;
using Microsoft.Extensions.Options;
using OpenTelemetry;

namespace GroundWerk.Workers.OutboxRelay;

/// <summary>
/// One pass over the outbox: it reads the unsent events, oldest first, and sends them one at a time,
/// marking each sent only once Event Hubs accepts it. A failed send or mark stops the pass, so no later
/// event gets ahead of it, and the next pass sends that event again, so every event is sent at least
/// once (docs/adr/0027-events-go-through-an-outbox-and-are-sent-at-least-once.md).
/// </summary>
public sealed class OutboxRelayPass(IOutboxStore store, IEventSender sender, IOptions<OutboxRelayOptions> options, ILogger<OutboxRelayPass> logger)
{
    /// <summary>The event hub that the events go to, which is also the name of its connection string.</summary>
    public const string EventHubName = "organizations";

    /// <summary>Sends the outbox's unsent events, and returns how many it sent and marked.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<OutboxEvent> events;

        // A workaround, since the poll runs every second and most find nothing: its SELECT runs with
        // instrumentation suppressed, so it records no SQL span and starts no trace of its own, even with
        // SQL command tracing on. Each send below is traced, in the trace of the request that saved it,
        // with its mark's UPDATE inside it.
        using (SuppressInstrumentationScope.Begin())
        {
            events = await store.ReadUnsentAsync(options.Value.BatchSize, cancellationToken);
        }

        var sent = 0;
        foreach (var outboxEvent in events)
        {
            if (!await SendAndMarkAsync(outboxEvent, cancellationToken))
            {
                break;
            }

            sent++;
        }

        return sent;
    }

    private async Task<bool> SendAndMarkAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken)
    {
        // The stored traceparent makes the send a child of the activity that saved the event. A row with
        // none, or one that doesn't parse, starts a trace of its own.
        ActivityContext.TryParse(outboxEvent.TraceParent, outboxEvent.TraceState, isRemote: true, out var parent);
        using var activity = OutboxRelayTelemetry.ActivitySource.StartActivity($"send {EventHubName}", ActivityKind.Producer, parent);
        activity?.SetTag("messaging.system", "eventhubs");
        activity?.SetTag("messaging.operation.type", "send");
        activity?.SetTag("messaging.destination.name", EventHubName);
        activity?.SetTag("messaging.message.id", outboxEvent.EventId.ToString());

        try
        {
            await sender.SendAsync(outboxEvent, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            activity?.AddException(exception);
            activity?.SetStatus(ActivityStatusCode.Error);
            OutboxRelayLog.SendFailed(logger, outboxEvent.EventId, outboxEvent.OrganizationId, exception);
            return false;
        }

        try
        {
            await store.MarkSentAsync(outboxEvent.EventId, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            activity?.AddException(exception);
            activity?.SetStatus(ActivityStatusCode.Error);
            OutboxRelayLog.MarkFailed(logger, outboxEvent.EventId, outboxEvent.OrganizationId, exception);
            return false;
        }

        OutboxRelayLog.Sent(logger, outboxEvent.EventId, outboxEvent.OrganizationId);
        return true;
    }
}
