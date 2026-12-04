using GroundWerk.Domain.Organizations;

namespace GroundWerk.Application.Organizations;

public static class OrganizationNameValidator
{
    public const string Field = "name";

    /// <summary>Returns the name's errors by field, or none when it's 1 to 200 characters once trimmed.</summary>
    public static IDictionary<string, string[]> Validate(string? name)
    {
        var trimmed = name?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return new Dictionary<string, string[]> { [Field] = ["A name is required."] };
        }

        if (trimmed.Length > Organization.MaxNameLength)
        {
            return new Dictionary<string, string[]>
            {
                [Field] = [$"A name must be {Organization.MaxNameLength} characters or fewer once trimmed."],
            };
        }

        return new Dictionary<string, string[]>();
    }
}
