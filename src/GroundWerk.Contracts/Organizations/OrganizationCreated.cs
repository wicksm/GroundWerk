namespace GroundWerk.Contracts.Organizations;

/// <summary>
/// Published once an organization is saved. Other teams code against it, so it stays a plain type,
/// and its status is the status's name rather than the domain's enum, since Contracts references
/// nothing.
/// </summary>
/// <param name="EventId">The event's own ID, which Event Hubs carries as the message ID, so a consumer can drop a duplicate.</param>
/// <param name="OrganizationId">The organization's ID, which Event Hubs carries as the partition key.</param>
/// <param name="Name">The organization's name.</param>
/// <param name="Status">The organization's status, such as Active.</param>
/// <param name="CreatedAt">When the organization was created, in UTC.</param>
public sealed record OrganizationCreated(Guid EventId, long OrganizationId, string Name, string Status, DateTime CreatedAt)
{
    /// <summary>
    /// The event's type as the outbox and Event Hubs carry it. It's fixed, rather than the C# type's
    /// name, so renaming or moving this type doesn't change what consumers read, and a change that
    /// breaks them comes as a new version.
    /// </summary>
    public const string TypeName = "organization.created.v1";
}
