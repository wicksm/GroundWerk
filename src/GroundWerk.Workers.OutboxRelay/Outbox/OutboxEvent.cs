namespace GroundWerk.Workers.OutboxRelay.Outbox;

/// <summary>An unsent event from the outbox, with the trace context of the activity that saved it.</summary>
public sealed record OutboxEvent(Guid EventId, string Type, long OrganizationId, string Body, string? TraceParent, string? TraceState);
