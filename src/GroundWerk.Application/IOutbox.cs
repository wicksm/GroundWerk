using GroundWerk.Contracts.Organizations;

namespace GroundWerk.Application;

/// <summary>
/// Adds events to the outbox, in the unit of work, so the next save writes each with the changes it
/// reports, in one transaction (docs/adr/0027-events-go-through-an-outbox-and-are-sent-at-least-once.md).
/// </summary>
public interface IOutbox
{
    void Add(OrganizationCreated organizationCreated);
}
