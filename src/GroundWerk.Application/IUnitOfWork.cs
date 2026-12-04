namespace GroundWerk.Application;

/// <summary>Saves, together, every change a handler made through its repositories.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
