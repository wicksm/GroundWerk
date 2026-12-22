using System.Globalization;
using GroundWerk.Contracts.Organizations;
using GroundWerk.Workers.OutboxRelay.Outbox;

namespace GroundWerk.UnitTests.OutboxRelay;

internal static class OutboxEvents
{
    /// <summary>An event for organization 100 + <paramref name="number"/>, whose ID ends in the number.</summary>
    public static OutboxEvent Numbered(int number, string? traceParent = null, string? traceState = null)
    {
        var eventId = Guid.Parse($"01940000-0000-7000-8000-{number.ToString("D12", CultureInfo.InvariantCulture)}");
        var organizationId = 100 + number;
        return new OutboxEvent(
            eventId,
            OrganizationCreated.TypeName,
            organizationId,
            $$"""{"eventId":"{{eventId}}","organizationId":{{organizationId}}}""",
            traceParent,
            traceState);
    }
}
