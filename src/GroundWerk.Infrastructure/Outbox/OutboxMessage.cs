namespace GroundWerk.Infrastructure.Outbox;

/// <summary>
/// A row of dbo.OutboxMessages: one event, saved with the change it reports, for OutboxRelay to send
/// (docs/adr/0027-events-go-through-an-outbox-and-are-sent-at-least-once.md). It belongs to
/// Infrastructure, not the domain, since it's how an event is stored, not a business rule.
/// </summary>
public sealed class OutboxMessage
{
    public OutboxMessage(Guid eventId, string type, long organizationId, string body, string? traceParent, string? traceState, DateTime createdAt)
    {
        EventId = eventId;
        Type = type;
        OrganizationId = organizationId;
        Body = body;
        TraceParent = traceParent;
        TraceState = traceState;
        CreatedAt = createdAt;
    }

    /// <summary>The order rows were inserted in, which SQL Server gives on insert.</summary>
    public long Position { get; private set; }

    public Guid EventId { get; private set; }

    /// <summary>The event's fixed type name, such as organization.created.v1.</summary>
    public string Type { get; private set; }

    /// <summary>The organization the event is about, which OutboxRelay sends as the partition key.</summary>
    public long OrganizationId { get; private set; }

    /// <summary>The event as JSON.</summary>
    public string Body { get; private set; }

    /// <summary>The W3C traceparent of the activity that saved the event, so its send joins that trace.</summary>
    public string? TraceParent { get; private set; }

    /// <summary>The W3C tracestate that went with <see cref="TraceParent"/>, if any.</summary>
    public string? TraceState { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>When OutboxRelay marked the event sent, once Event Hubs accepted it.</summary>
    public DateTime? SentAt { get; private set; }
}
