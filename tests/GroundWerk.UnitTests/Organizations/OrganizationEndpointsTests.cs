using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GroundWerk.Application;
using GroundWerk.Application.Organizations;
using GroundWerk.UnitTests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace GroundWerk.UnitTests.Organizations;

public class OrganizationEndpointsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 8, 30, 0, TimeSpan.Zero);

    private readonly FakeOrganizationRepository organizations = new();
    private readonly FakeOutbox outbox = new();
    private readonly FakeUnitOfWork unitOfWork;

    public OrganizationEndpointsTests()
    {
        unitOfWork = new FakeUnitOfWork(organizations, outbox);
    }

    [Fact]
    public async Task PostSavesAnActiveOrganizationAndReturns201WithItsLocationAndBody()
    {
        await using var factory = CreateFactory("api");
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/organizations", new { name = "  Example Organization  " }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/organizations/1", response.Headers.Location?.OriginalString);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        AssertOrganization(body, 1, "Example Organization");
        Assert.Equal(1, unitOfWork.Saves);
        var saved = Assert.Single(organizations.Saved);
        Assert.Equal("Example Organization", saved.Name);
        var created = Assert.Single(outbox.Saved);
        Assert.Equal(1, created.OrganizationId);
        Assert.Equal("Example Organization", created.Name);
        Assert.Equal("Active", created.Status);
        Assert.Equal(Now.UtcDateTime, created.CreatedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task PostAcceptsANameOf200CharactersOnceTrimmed(string padding)
    {
        await using var factory = CreateFactory("api");
        using var client = factory.CreateClient();
        var name = new string('a', 200);

        using var response = await client.PostAsJsonAsync("/organizations", new { name = padding + name + padding }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        AssertOrganization(body, 1, name);
        Assert.Equal(name, Assert.Single(organizations.Saved).Name);
    }

    public static TheoryData<string> BodiesWithAMissingBlankOrTooLongName =>
    [
        "{}",
        """{"name":null}""",
        """{"name":""}""",
        """{"name":"   "}""",
        JsonSerializer.Serialize(new { name = new string('a', 201) }),
    ];

    [Theory]
    [MemberData(nameof(BodiesWithAMissingBlankOrTooLongName))]
    public async Task PostReturns400ProblemDetailsForAMissingBlankOrTooLongName(string json)
    {
        await using var factory = CreateFactory("api");
        using var client = factory.CreateClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(new Uri("/organizations", UriKind.Relative), content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal(JsonValueKind.Array, problem.GetProperty("errors").GetProperty("name").ValueKind);
        Assert.Equal(0, unitOfWork.Saves);
        Assert.Empty(outbox.Saved);
    }

    [Fact]
    public async Task PostReturns400ProblemDetailsForAMissingBody()
    {
        await using var factory = CreateFactory("api");
        using var client = factory.CreateClient();
        using var content = new StringContent(string.Empty, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(new Uri("/organizations", UriKind.Relative), content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, unitOfWork.Saves);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task PostReturns400ProblemDetailsForAMalformedBodyInEachEnvironment(string environment)
    {
        await using var factory = CreateFactory("api", environment);
        using var client = factory.CreateClient();
        using var content = new StringContent("{\"name\":", Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(new Uri("/organizations", UriKind.Relative), content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, unitOfWork.Saves);
    }

    [Fact]
    public async Task PostLogsTheNewOrganizationsId()
    {
        await using var factory = CreateFactory("api", configure: builder => builder.ConfigureLogging(logging => logging.AddFakeLogging()));
        using var client = factory.CreateClient();
        var collector = factory.Services.GetFakeLogCollector();

        using var response = await client.PostAsJsonAsync("/organizations", new { name = "Example Organization" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = Assert.Single(collector.GetSnapshot(), record => record.Id.Name == "Created");
        Assert.Equal(LogLevel.Information, created.Level);
        Assert.Equal("1", created.GetStructuredStateValue("OrganizationId"));
    }

    [Fact]
    public async Task GetReturnsASavedOrganization()
    {
        await using var factory = CreateFactory("api");
        using var client = factory.CreateClient();
        using var created = await client.PostAsJsonAsync("/organizations", new { name = "Example Organization" }, TestContext.Current.CancellationToken);

        using var response = await client.GetAsync(created.Headers.Location, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        AssertOrganization(body, 1, "Example Organization");
    }

    [Fact]
    public async Task GetReturns404ProblemDetailsForAnIdWithNoOrganization()
    {
        await using var factory = CreateFactory("api");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/organizations/42", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(404, problem.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task BothRoutesAre404InTheJobsRole()
    {
        await using var factory = CreateFactory("jobs");
        using var client = factory.CreateClient();

        using var post = await client.PostAsJsonAsync("/organizations", new { name = "Example Organization" }, TestContext.Current.CancellationToken);
        using var get = await client.GetAsync(new Uri("/organizations/1", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(0, unitOfWork.Saves);
    }

    private static void AssertOrganization(JsonElement body, long id, string name)
    {
        Assert.Equal(["createdAt", "id", "name", "status", "updatedAt"], body.EnumerateObject().Select(property => property.Name).Order());
        Assert.Equal(id, body.GetProperty("id").GetInt64());
        Assert.Equal(name, body.GetProperty("name").GetString());
        Assert.Equal("Active", body.GetProperty("status").GetString());
        Assert.Equal(Now, body.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(Now, body.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.EndsWith("Z", body.GetProperty("createdAt").GetString(), StringComparison.Ordinal);
    }

    private WebApplicationFactory<Program> CreateFactory(string role, string? environment = null, Action<IWebHostBuilder>? configure = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Role", role);
            if (environment is not null)
            {
                builder.UseEnvironment(environment);
            }

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IOrganizationRepository>(organizations);
                services.AddSingleton<IOutbox>(outbox);
                services.AddSingleton<IUnitOfWork>(unitOfWork);
                services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
            });
            configure?.Invoke(builder);
        });
}
