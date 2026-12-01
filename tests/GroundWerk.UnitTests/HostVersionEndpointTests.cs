using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GroundWerk.Host;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GroundWerk.UnitTests;

public class HostVersionEndpointTests
{
    [Theory]
    [InlineData("api")]
    [InlineData("jobs")]
    public async Task VersionAnswersWithVersionAndRoleInEachRole(string role)
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("Role", role));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/version", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(JsonValueKind.Object, body.ValueKind);
        Assert.Equal(2, body.EnumerateObject().Count());
        Assert.Equal(HostVersion.Current, body.GetProperty("version").GetString());
        Assert.Equal(role, body.GetProperty("role").GetString());
    }
}
