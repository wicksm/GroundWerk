using System.Diagnostics;
using System.Text.Json;
using GroundWerk.Application;
using GroundWerk.Contracts.Organizations;

namespace GroundWerk.Infrastructure.Outbox;

/// <summary>
/// Adds each event to the same DbContext as the changes it reports, so the unit of work's one save
/// writes them in one transaction (docs/adr/0027-events-go-through-an-outbox-and-are-sent-at-least-once.md).
/// </summary>
internal sealed class OutboxWriter(GroundWerkDbContext context, TimeProvider timeProvider) : IOutbox
{
    public void Add(OrganizationCreated organizationCreated)
    {
        ArgumentNullException.ThrowIfNull(organizationCreated);

        // The current activity, such as the request's, so OutboxRelay's send joins its trace.
        var activity = Activity.Current;
        var traceParent = activity?.IdFormat == ActivityIdFormat.W3C ? activity.Id : null;

        context.Set<OutboxMessage>().Add(new OutboxMessage(
            organizationCreated.EventId,
            OrganizationCreated.TypeName,
            organizationCreated.OrganizationId,
            JsonSerializer.Serialize(organizationCreated, JsonSerializerOptions.Web),
            traceParent,
            traceParent is null ? null : activity?.TraceStateString,
            timeProvider.GetUtcNow().UtcDateTime));
    }
}
