using GroundWerk.Domain.Organizations;

namespace GroundWerk.Application.Organizations;

/// <summary>The organization that was saved, or the errors by field that stopped it.</summary>
public sealed class CreateOrganizationResult
{
    private CreateOrganizationResult(Organization? organization, IDictionary<string, string[]> errors)
    {
        Organization = organization;
        Errors = errors;
    }

    public Organization? Organization { get; }

    public IDictionary<string, string[]> Errors { get; }

    public static CreateOrganizationResult Created(Organization organization) =>
        new(organization, new Dictionary<string, string[]>());

    public static CreateOrganizationResult Invalid(IDictionary<string, string[]> errors) =>
        new(null, errors);
}
