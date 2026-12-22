using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GroundWerk.Infrastructure;
using GroundWerk.IntegrationTests.Outbox;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace GroundWerk.IntegrationTests.Organizations;

/// <summary>
/// Calls POST /organizations through the Host against the container's database and reads the outbox
/// straight from SQL Server. Each request carries a traceparent with a trace ID of its own, which the
/// outbox row keeps, so each test finds only its own rows, whatever other tests have saved.
/// </summary>
public class OrganizationOutboxTests(SqlServerFixture sqlServer)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PostSavesTheOrganizationAndOneOutboxRowForItsCreatedEvent()
    {
        var traceId = ActivityTraceId.CreateRandom().ToHexString();
        var name = UniqueName();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await PostAsync(client, name, traceId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var organization = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var id = organization.GetProperty("id").GetInt64();
        var row = Assert.Single(await OutboxRow.ReadByOrganizationAsync(sqlServer.ConnectionString, id));
        Assert.Equal("organization.created.v1", row.Type);
        Assert.StartsWith($"00-{traceId}-", row.TraceParent, StringComparison.Ordinal);
        Assert.Equal(Now.UtcDateTime, row.CreatedAt);
        Assert.Null(row.SentAt);

        using var body = JsonDocument.Parse(row.Body);
        Assert.Equal(row.EventId, body.RootElement.GetProperty("eventId").GetGuid());
        Assert.Equal(id, body.RootElement.GetProperty("organizationId").GetInt64());
        Assert.Equal(name, body.RootElement.GetProperty("name").GetString());
        Assert.Equal("Active", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(Now, body.RootElement.GetProperty("createdAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task AFailedOutboxInsertLeavesNeitherTheOrganizationNorItsOutboxRowSaved()
    {
        var traceId = ActivityTraceId.CreateRandom().ToHexString();
        var name = UniqueName();
        var interceptor = new FailOutboxInsertInterceptor();
        await using var factory = CreateFactory(services =>
            services.ConfigureDbContext<GroundWerkDbContext>(options => options.AddInterceptors(interceptor)));
        using var client = factory.CreateClient();

        using var response = await PostAsync(client, name, traceId);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        // The organization's INSERT reached SQL Server before the outbox's failed, so only the
        // transaction's rollback can have taken it back.
        Assert.True(interceptor.FailedTheOutboxInsertAfterTheOrganizationInsert);
        Assert.Equal(0, await CountOrganizationsAsync(name));
        Assert.Empty(await OutboxRow.ReadByTraceAsync(sqlServer.ConnectionString, traceId));
    }

    [Fact]
    public async Task ABlankNameWritesNoOutboxRow()
    {
        var traceId = ActivityTraceId.CreateRandom().ToHexString();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await PostAsync(client, "   ", traceId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await OutboxRow.ReadByTraceAsync(sqlServer.ConnectionString, traceId));
    }

    private static string UniqueName() => $"Integration {Guid.NewGuid():N}";

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string name, string traceId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/organizations", UriKind.Relative))
        {
            Content = JsonContent.Create(new { name }),
        };
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom().ToHexString()}-01");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<int> CountOrganizationsAsync(string name)
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand("SELECT COUNT(*) FROM dbo.Organizations WHERE Name = @Name", connection);
        command.Parameters.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 200) { Value = name });
        return (int)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private WebApplicationFactory<Program> CreateFactory(Action<IServiceCollection>? configure = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Role", "api");
            builder.UseSetting("ConnectionStrings:groundwerk", sqlServer.ConnectionString);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
                configure?.Invoke(services);
            });
        });

    /// <summary>
    /// Makes the outbox's INSERT fail in SQL Server, by setting the event's body to NULL, which the
    /// table doesn't allow, after checking that the organization's INSERT goes first, in the same
    /// command or an earlier one.
    /// </summary>
    private sealed class FailOutboxInsertInterceptor : DbCommandInterceptor
    {
        private bool organizationInsertSent;

        public bool FailedTheOutboxInsertAfterTheOrganizationInsert { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            var text = command.CommandText;
            var organizationInsert = text.IndexOf("INSERT INTO [dbo].[Organizations]", StringComparison.Ordinal);
            var outboxInsert = text.IndexOf("INSERT INTO [dbo].[OutboxMessages]", StringComparison.Ordinal);
            organizationInsertSent |= organizationInsert >= 0 && (outboxInsert < 0 || organizationInsert < outboxInsert);

            if (outboxInsert >= 0)
            {
                var body = command.Parameters.Cast<DbParameter>()
                    .Single(parameter => parameter.Value is string value && value.StartsWith("{\"eventId\":", StringComparison.Ordinal));
                body.Value = DBNull.Value;
                FailedTheOutboxInsertAfterTheOrganizationInsert = organizationInsertSent;
            }

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
