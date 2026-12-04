using GroundWerk.Application.Organizations;
using GroundWerk.Domain.Organizations;

namespace GroundWerk.UnitTests.Fakes;

/// <summary>Organizations in memory, which get their IDs on add, as HiLo gives them.</summary>
internal sealed class FakeOrganizationRepository : IOrganizationRepository, IFakeRepository
{
    private readonly List<Organization> added = [];
    private long nextId = 1;

    public List<Organization> Saved { get; } = [];

    public Task AddAsync(Organization organization, CancellationToken cancellationToken)
    {
        typeof(Organization).GetProperty(nameof(Organization.Id))!.SetValue(organization, nextId++);
        added.Add(organization);
        return Task.CompletedTask;
    }

    public Task<Organization?> FindAsync(long id, CancellationToken cancellationToken) =>
        Task.FromResult(Saved.SingleOrDefault(organization => organization.Id == id));

    public int SaveAdded()
    {
        var count = added.Count;
        Saved.AddRange(added);
        added.Clear();
        return count;
    }
}
