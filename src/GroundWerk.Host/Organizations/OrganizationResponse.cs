using GroundWerk.Domain.Organizations;

namespace GroundWerk.Host.Organizations;

/// <summary>An organization as the API returns it, without its row version.</summary>
public sealed record OrganizationResponse(long Id, string Name, string Status, DateTime CreatedAt, DateTime UpdatedAt)
{
    public static OrganizationResponse From(Organization organization)
    {
        ArgumentNullException.ThrowIfNull(organization);
        return new(organization.Id, organization.Name, organization.Status.ToString(), organization.CreatedAt, organization.UpdatedAt);
    }
}
