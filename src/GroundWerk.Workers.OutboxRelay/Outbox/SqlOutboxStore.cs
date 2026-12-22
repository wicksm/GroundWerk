using System.Data;
using Microsoft.Data.SqlClient;

namespace GroundWerk.Workers.OutboxRelay.Outbox;

/// <summary>
/// Reads and marks dbo.OutboxMessages with Microsoft.Data.SqlClient, since a worker never references
/// Infrastructure or its DbContext (AGENTS.md). Every value goes in as a parameter.
/// </summary>
public sealed class SqlOutboxStore(string connectionString, TimeProvider timeProvider) : IOutboxStore
{
    private const string ReadUnsentSql = """
        SELECT TOP (@Count) EventId, Type, OrganizationId, Body, TraceParent, TraceState
        FROM dbo.OutboxMessages
        WHERE SentAt IS NULL
        ORDER BY Position;
        """;

    private const string MarkSentSql = """
        UPDATE dbo.OutboxMessages
        SET SentAt = @SentAt
        WHERE EventId = @EventId AND SentAt IS NULL;
        """;

    public async Task<IReadOnlyList<OutboxEvent>> ReadUnsentAsync(int count, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(ReadUnsentSql, connection);
        command.Parameters.Add(new SqlParameter("@Count", SqlDbType.Int) { Value = count });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var events = new List<OutboxEvent>();
        while (await reader.ReadAsync(cancellationToken))
        {
            events.Add(new OutboxEvent(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetInt64(2),
                reader.GetString(3),
                await reader.IsDBNullAsync(4, cancellationToken) ? null : reader.GetString(4),
                await reader.IsDBNullAsync(5, cancellationToken) ? null : reader.GetString(5)));
        }

        return events;
    }

    public async Task MarkSentAsync(Guid eventId, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(MarkSentSql, connection);
        command.Parameters.Add(new SqlParameter("@EventId", SqlDbType.UniqueIdentifier) { Value = eventId });
        command.Parameters.Add(new SqlParameter("@SentAt", SqlDbType.DateTime2) { Value = timeProvider.GetUtcNow().UtcDateTime });

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
