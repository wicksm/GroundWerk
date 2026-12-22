using GroundWerk.Contracts.Organizations;
using GroundWerk.Domain.Organizations;

namespace GroundWerk.Application.Organizations;

public sealed class CreateOrganizationHandler(IOrganizationRepository organizations, IOutbox outbox, IUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    public async Task<CreateOrganizationResult> HandleAsync(string? name, CancellationToken cancellationToken)
    {
        var errors = OrganizationNameValidator.Validate(name);
        if (errors.Count > 0)
        {
            return CreateOrganizationResult.Invalid(errors);
        }

        var now = timeProvider.GetUtcNow();
        var organization = Organization.Create(name!, now);
        // The organization has its ID once it's added, since HiLo gives it, so its event can carry it.
        await organizations.AddAsync(organization, cancellationToken);
        outbox.Add(new OrganizationCreated(
            Guid.CreateVersion7(now),
            organization.Id,
            organization.Name,
            organization.Status.ToString(),
            organization.CreatedAt));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return CreateOrganizationResult.Created(organization);
    }
}
