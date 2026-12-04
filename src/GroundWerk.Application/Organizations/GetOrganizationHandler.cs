using GroundWerk.Domain.Organizations;

namespace GroundWerk.Application.Organizations;

public sealed class GetOrganizationHandler(IOrganizationRepository organizations)
{
    public Task<Organization?> HandleAsync(long id, CancellationToken cancellationToken) =>
        organizations.FindAsync(id, cancellationToken);
}
