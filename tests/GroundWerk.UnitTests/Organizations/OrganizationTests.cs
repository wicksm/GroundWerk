using GroundWerk.Domain.Organizations;

namespace GroundWerk.UnitTests.Organizations;

public class OrganizationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 30, 0, TimeSpan.FromHours(2));

    [Fact]
    public void CreateTrimsTheName()
    {
        var organization = Organization.Create("  Example Organization  ", Now);

        Assert.Equal("Example Organization", organization.Name);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void CreateAcceptsANameOfOneTo200Characters(int length)
    {
        var name = new string('a', length);

        var organization = Organization.Create($"  {name}  ", Now);

        Assert.Equal(name, organization.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void CreateRejectsAnEmptyOrBlankName(string name)
    {
        Assert.Throws<ArgumentException>(() => Organization.Create(name, Now));
    }

    [Fact]
    public void CreateRejectsANameOf201Characters()
    {
        Assert.Throws<ArgumentException>(() => Organization.Create(new string('a', 201), Now));
    }

    [Fact]
    public void CreateRejectsANullName()
    {
        Assert.Throws<ArgumentNullException>(() => Organization.Create(null!, Now));
    }

    [Fact]
    public void CreateMakesAnActiveOrganization()
    {
        var organization = Organization.Create("Example Organization", Now);

        Assert.Equal(OrganizationStatus.Active, organization.Status);
    }

    [Fact]
    public void CreateSetsCreatedAndUpdatedTimesFromTheGivenClockInUtc()
    {
        var organization = Organization.Create("Example Organization", Now);

        var expected = new DateTime(2026, 12, 4, 8, 30, 0, DateTimeKind.Utc);
        Assert.Equal(expected, organization.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, organization.CreatedAt.Kind);
        Assert.Equal(expected, organization.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, organization.UpdatedAt.Kind);
    }

    [Fact]
    public void HasOnlyTheAgreedProperties()
    {
        var properties = typeof(Organization).GetProperties().Select(property => property.Name).Order();

        Assert.Equal(["CreatedAt", "Id", "Name", "RowVersion", "Status", "UpdatedAt"], properties);
    }

    [Fact]
    public void StatusIsActiveOrInactive()
    {
        Assert.Equal(["Active", "Inactive"], Enum.GetNames<OrganizationStatus>());
    }
}
