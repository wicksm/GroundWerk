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
}
