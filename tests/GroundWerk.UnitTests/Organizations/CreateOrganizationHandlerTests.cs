using System.Globalization;
using GroundWerk.Application.Organizations;
using GroundWerk.Contracts.Organizations;
using GroundWerk.UnitTests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GroundWerk.UnitTests.Organizations;

public class CreateOrganizationHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 30, 0, TimeSpan.Zero);

    private readonly FakeOrganizationRepository organizations = new();
    private readonly FakeOutbox outbox = new();
    private readonly FakeUnitOfWork unitOfWork;
    private readonly CreateOrganizationHandler handler;

    public CreateOrganizationHandlerTests()
    {
        unitOfWork = new FakeUnitOfWork(organizations, outbox);
        handler = new CreateOrganizationHandler(organizations, outbox, unitOfWork, new FakeTimeProvider(Now));
    }

    [Fact]
    public async Task SavesOneOrganizationCreatedEventWithTheOrganizationInOneSave()
    {
        var result = await handler.HandleAsync("  Example Organization  ", TestContext.Current.CancellationToken);

        var organization = Assert.Single(organizations.Saved);
        Assert.Same(organization, result.Organization);
        var created = Assert.Single(outbox.Saved);
        Assert.Equal(organization.Id, created.OrganizationId);
        Assert.Equal("Example Organization", created.Name);
        Assert.Equal("Active", created.Status);
        Assert.Equal(Now.UtcDateTime, created.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, created.CreatedAt.Kind);
        Assert.Equal(1, unitOfWork.Saves);
    }

    [Fact]
    public async Task GivesEachEventAVersion7IdFromTheClock()
    {
        await handler.HandleAsync("First Organization", TestContext.Current.CancellationToken);
        await handler.HandleAsync("Second Organization", TestContext.Current.CancellationToken);

        Assert.Equal(2, outbox.Saved.Select(created => created.EventId).Distinct().Count());
        Assert.All(outbox.Saved, created =>
        {
            Assert.Equal(7, created.EventId.Version);
            // A version 7 ID starts with the Unix time in milliseconds, here the fake clock's.
            Assert.Equal(Now.ToUnixTimeMilliseconds(), long.Parse(created.EventId.ToString("N")[..12], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task WritesNoEventAndSavesNothingForAMissingOrBlankName(string? name)
    {
        var result = await handler.HandleAsync(name, TestContext.Current.CancellationToken);

        Assert.Null(result.Organization);
        Assert.Empty(outbox.Saved);
        Assert.Empty(organizations.Saved);
        Assert.Equal(0, unitOfWork.Saves);
    }

    [Fact]
    public async Task WritesNoEventForANameOf201Characters()
    {
        await handler.HandleAsync(new string('a', 201), TestContext.Current.CancellationToken);

        Assert.Empty(outbox.Saved);
        Assert.Equal(0, unitOfWork.Saves);
    }

    [Fact]
    public void TheEventsTypeNameIsFixedAndVersioned()
    {
        Assert.Equal("organization.created.v1", OrganizationCreated.TypeName);
    }
}
