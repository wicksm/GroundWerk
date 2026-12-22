using System.Data;
using Microsoft.Data.SqlClient;

namespace GroundWerk.IntegrationTests.Outbox;

/// <summary>A row of dbo.OutboxMessages as the tests read it straight from SQL Server.</summary>
internal sealed record OutboxRow(long Position, Guid EventId, string Type, long OrganizationId, string Body, string? TraceParent, string? TraceState, DateTime CreatedAt, DateTime? SentAt)
{
    private const string Columns = "Position, EventId, Type, OrganizationId, Body, TraceParent, TraceState, CreatedAt, SentAt";

    /// <summary>The rows of one trace, whose traceparent starts with its trace ID.</summary>
    public static Task<List<OutboxRow>> ReadByTraceAsync(string connectionString, string traceId) =>
        ReadAsync(
            connectionString,
            $"SELECT {Columns} FROM dbo.OutboxMessages WHERE TraceParent LIKE @Pattern ORDER BY Position",
            new SqlParameter("@Pattern", SqlDbType.VarChar, 55) { Value = $"00-{traceId}-%" });

    public static Task<List<OutboxRow>> ReadByOrganizationAsync(string connectionString, long organizationId) =>
        ReadAsync(
            connectionString,
            $"SELECT {Columns} FROM dbo.OutboxMessages WHERE OrganizationId = @OrganizationId ORDER BY Position",
            new SqlParameter("@OrganizationId", SqlDbType.BigInt) { Value = organizationId });

    public static async Task<OutboxRow> ReadAsync(string connectionString, Guid eventId) =>
        Assert.Single(await ReadAsync(
            connectionString,
            $"SELECT {Columns} FROM dbo.OutboxMessages WHERE EventId = @EventId",
            new SqlParameter("@EventId", SqlDbType.UniqueIdentifier) { Value = eventId }));

    /// <summary>Inserts an unsent row as OutboxWriter would, so SQL Server gives it the next Position.</summary>
    public static async Task InsertAsync(string connectionString, Guid eventId, long organizationId, string? traceParent, DateTime createdAt)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            """
            INSERT INTO dbo.OutboxMessages (EventId, Type, OrganizationId, Body, TraceParent, TraceState, CreatedAt)
            VALUES (@EventId, @Type, @OrganizationId, @Body, @TraceParent, NULL, @CreatedAt);
            """,
            connection);
        command.Parameters.Add(new SqlParameter("@EventId", SqlDbType.UniqueIdentifier) { Value = eventId });
        command.Parameters.Add(new SqlParameter("@Type", SqlDbType.VarChar, 100) { Value = "organization.created.v1" });
        command.Parameters.Add(new SqlParameter("@OrganizationId", SqlDbType.BigInt) { Value = organizationId });
        command.Parameters.Add(new SqlParameter("@Body", SqlDbType.NVarChar, -1) { Value = $$"""{"eventId":"{{eventId}}"}""" });
        command.Parameters.Add(new SqlParameter("@TraceParent", SqlDbType.VarChar, 55) { Value = (object?)traceParent ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@CreatedAt", SqlDbType.DateTime2) { Value = createdAt });
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<List<OutboxRow>> ReadAsync(string connectionString, string sql, SqlParameter parameter)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add(parameter);

        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var rows = new List<OutboxRow>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add(new OutboxRow(
                reader.GetInt64(0),
                reader.GetGuid(1),
                reader.GetString(2),
                reader.GetInt64(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetDateTime(7),
                reader.IsDBNull(8) ? null : reader.GetDateTime(8)));
        }

        return rows;
    }
}
