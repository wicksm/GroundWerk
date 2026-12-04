using GroundWerk.Application.Organizations;
using GroundWerk.Domain.Organizations;
using Microsoft.EntityFrameworkCore;

namespace GroundWerk.Infrastructure.Organizations;

internal sealed class OrganizationRepository(GroundWerkDbContext context) : IOrganizationRepository
{
    // AddAsync, not Add, since HiLo may read the next block of IDs from the sequence.
    public async Task AddAsync(Organization organization, CancellationToken cancellationToken) =>
        await context.Set<Organization>().AddAsync(organization, cancellationToken);

    public async Task<Organization?> FindAsync(long id, CancellationToken cancellationToken) =>
        await context.Set<Organization>().FindAsync([id], cancellationToken);
}
