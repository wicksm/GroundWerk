using System.Data;
using Microsoft.Data.SqlClient;

namespace GroundWerk.IntegrationTests;

public class DacpacDeployTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task DacpacDeploysTheOrganizationIdsSequence()
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            "SELECT CAST(start_value AS bigint), CAST(increment AS bigint) FROM sys.sequences WHERE object_id = OBJECT_ID(@name, 'SO')",
            connection);
        command.Parameters.Add(new SqlParameter("@name", SqlDbType.NVarChar, 256) { Value = "dbo.OrganizationIds" });

        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);

        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, reader.GetInt64(0));
        Assert.Equal(10, reader.GetInt64(1));
    }

    [Fact]
    public async Task DacpacDeploysTheOutboxTableClusteredOnPositionWithItsIndexes()
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            """
            SELECT name, type_desc, is_primary_key, is_unique_constraint, filter_definition
            FROM sys.indexes
            WHERE object_id = OBJECT_ID(@name, 'U') AND type > 0
            ORDER BY name
            """,
            connection);
        command.Parameters.Add(new SqlParameter("@name", SqlDbType.NVarChar, 256) { Value = "dbo.OutboxMessages" });

        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var indexes = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            var filter = await reader.IsDBNullAsync(4, TestContext.Current.CancellationToken) ? "" : " " + reader.GetString(4);
            indexes.Add($"{reader.GetString(0)} {reader.GetString(1)} pk={reader.GetBoolean(2)} unique={reader.GetBoolean(3)}{filter}");
        }

        Assert.Equal(
            [
                "IX_OutboxMessages_Unsent NONCLUSTERED pk=False unique=False ([SentAt] IS NULL)",
                "PK_OutboxMessages NONCLUSTERED pk=True unique=False",
                "UQ_OutboxMessages_Position CLUSTERED pk=False unique=True",
            ],
            indexes);
    }
}
