using GroundWerk.Application;
using GroundWerk.Contracts.Organizations;

namespace GroundWerk.UnitTests.Fakes;

/// <summary>An outbox in memory, whose added events FakeUnitOfWork saves with the repositories' changes.</summary>
internal sealed class FakeOutbox : IOutbox, IFakeRepository
{
    private readonly List<OrganizationCreated> added = [];

    public List<OrganizationCreated> Saved { get; } = [];

    public void Add(OrganizationCreated organizationCreated) => added.Add(organizationCreated);

    public int SaveAdded()
    {
        var count = added.Count;
        Saved.AddRange(added);
        added.Clear();
        return count;
    }
}
