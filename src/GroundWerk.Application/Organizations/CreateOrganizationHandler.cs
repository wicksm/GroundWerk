using GroundWerk.Domain.Organizations;

namespace GroundWerk.Application.Organizations;

public sealed class CreateOrganizationHandler(IOrganizationRepository organizations, IUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    public async Task<CreateOrganizationResult> HandleAsync(string? name, CancellationToken cancellationToken)
    {
        var errors = OrganizationNameValidator.Validate(name);
        if (errors.Count > 0)
        {
            return CreateOrganizationResult.Invalid(errors);
        }

        var organization = Organization.Create(name!, timeProvider.GetUtcNow());
        await organizations.AddAsync(organization, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return CreateOrganizationResult.Created(organization);
    }
}
