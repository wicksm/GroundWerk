using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace GroundWerk.IntegrationTests.Organizations;

/// <summary>
/// Calls the organizations API through the Host in the api role, against the container's database.
/// Other tests and earlier runs may have saved organizations there, so each test makes its own, with
/// a name no other has, and checks only those, which lets the tests run in any order.
/// </summary>
public class OrganizationApiTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task PostSavesAnOrganizationThatGetReadsBackFromSqlServer()
    {
        var now = new DateTimeOffset(2026, 12, 17, 9, 15, 30, TimeSpan.Zero);
        var name = UniqueName();
        Uri? location;
        await using (var factory = CreateFactory(now))
        {
            using var client = factory.CreateClient();
            using var created = await client.PostAsJsonAsync("/organizations", new { name = "  " + name + "  " }, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            location = created.Headers.Location;
        }

        // A second Host, which shares nothing with the first but the database, so the organization
        // it returns can only have come from SQL Server.
        await using var reader = CreateFactory(now);
        using var readerClient = reader.CreateClient();
        using var response = await readerClient.GetAsync(location, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal($"/organizations/{body.GetProperty("id").GetInt64()}", location?.OriginalString);
        Assert.Equal(name, body.GetProperty("name").GetString());
        Assert.Equal("Active", body.GetProperty("status").GetString());
        Assert.Equal(now, body.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(now, body.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.EndsWith("Z", body.GetProperty("createdAt").GetString(), StringComparison.Ordinal);
        Assert.EndsWith("Z", body.GetProperty("updatedAt").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TwoOrganizationsGetDifferentIdsFromTheSequence()
    {
        await using var factory = CreateFactory(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));
        using var client = factory.CreateClient();
        var firstName = UniqueName();
        var secondName = UniqueName();

        var firstId = await CreateAsync(client, firstName);
        var secondId = await CreateAsync(client, secondName);

        Assert.NotEqual(firstId, secondId);
        Assert.Equal(firstName, await ReadNameAsync(client, firstId));
        Assert.Equal(secondName, await ReadNameAsync(client, secondId));
    }

    [Fact]
    public async Task PostReturns400ProblemDetailsForABlankName()
    {
        await using var factory = CreateFactory(new DateTimeOffset(2026, 12, 17, 11, 0, 0, TimeSpan.Zero));
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/organizations", new { name = "   " }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal(JsonValueKind.Array, problem.GetProperty("errors").GetProperty("name").ValueKind);
    }

    [Fact]
    public async Task GetReturns404ProblemDetailsForAnIdNoOrganizationHas()
    {
        await using var factory = CreateFactory(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
        using var client = factory.CreateClient();

        // The sequence counts up from 1, so no organization gets the largest ID a bigint holds.
        using var response = await client.GetAsync(new Uri($"/organizations/{long.MaxValue}", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(404, problem.GetProperty("status").GetInt32());
    }

    private static string UniqueName() => $"Integration {Guid.NewGuid():N}";

    private static async Task<long> CreateAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync("/organizations", new { name }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return body.GetProperty("id").GetInt64();
    }

    private static async Task<string?> ReadNameAsync(HttpClient client, long id)
    {
        using var response = await client.GetAsync(new Uri($"/organizations/{id}", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return body.GetProperty("name").GetString();
    }

    // Each test starts its own Host, with a clock of its own, so no test's times depend on another's.
    private WebApplicationFactory<Program> CreateFactory(DateTimeOffset now) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Role", "api");
            builder.UseSetting("ConnectionStrings:groundwerk", sqlServer.ConnectionString);
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new FakeTimeProvider(now)));
        });
}
