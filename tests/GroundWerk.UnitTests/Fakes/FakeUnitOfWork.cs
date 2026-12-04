using GroundWerk.Application;

namespace GroundWerk.UnitTests.Fakes;

/// <summary>A unit of work in memory, which saves what its fake repositories added.</summary>
internal sealed class FakeUnitOfWork(params IFakeRepository[] repositories) : IUnitOfWork
{
    public int Saves { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Saves++;
        return Task.FromResult(repositories.Sum(repository => repository.SaveAdded()));
    }
}
