namespace GroundWerk.Domain.Organizations;

public sealed class Organization
{
    public const int MaxNameLength = 200;

    private Organization(string name, OrganizationStatus status, DateTime createdAt, DateTime updatedAt)
    {
        Name = name;
        Status = status;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public long Id { get; private set; }

    public string Name { get; private set; }

    public OrganizationStatus Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    /// <summary>Creates an active organization whose name is 1 to <see cref="MaxNameLength"/> characters once trimmed.</summary>
    public static Organization Create(string name, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);

        var trimmed = name.Trim();
        if (trimmed.Length is 0 or > MaxNameLength)
        {
            throw new ArgumentException($"An organization's name must be 1 to {MaxNameLength} characters once trimmed.", nameof(name));
        }

        var utcNow = now.UtcDateTime;
        return new Organization(trimmed, OrganizationStatus.Active, utcNow, utcNow);
    }
}
