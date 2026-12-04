using GroundWerk.Domain.Organizations;

namespace GroundWerk.Application.Organizations;

public interface IOrganizationRepository
{
    /// <summary>Adds an organization to the unit of work and gives it its ID, which the save then inserts.</summary>
    Task AddAsync(Organization organization, CancellationToken cancellationToken);

    Task<Organization?> FindAsync(long id, CancellationToken cancellationToken);
}
