using System.Reflection;
using System.Security.Cryptography;
using GroundWerk.IntegrationTests;
using Microsoft.Data.SqlClient;
using Microsoft.SqlServer.Dac;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(SqlServerFixture))]

namespace GroundWerk.IntegrationTests;

/// <summary>
/// Starts one SQL Server container for the whole test run, from the image and tag the AppHost runs,
/// and deploys the solution's dacpac into its groundwerk database before the first test
/// (docs/adr/0026). Disposing it at the run's end removes the container, and Testcontainers' Ryuk
/// container removes it if the run dies first.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private const string DatabaseName = "groundwerk";

    private readonly MsSqlContainer container = new MsSqlBuilder(ReadMetadata("SqlServerImage"))
        // Made for each run, so nothing in the repo looks like a secret. SQL Server asks for three
        // kinds of character, and leaving out symbols keeps it safe in a connection string.
        .WithPassword(
            RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ", 8)
            + RandomNumberGenerator.GetString("abcdefghijkmnopqrstuvwxyz", 8)
            + RandomNumberGenerator.GetString("0123456789", 8))
        .Build();

    /// <summary>
    /// The groundwerk database's connection string, at Testcontainers' Hostname and mapped port,
    /// never localhost, since Docker runs outside the tests' own container (AGENTS.md).
    /// </summary>
    public string ConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await container.StartAsync(cancellationToken);

        // GetConnectionString builds the address from the container's Hostname and mapped port.
        var master = container.GetConnectionString();
        ConnectionString = new SqlConnectionStringBuilder(master) { InitialCatalog = DatabaseName }.ConnectionString;

        // The dacpac targets Azure SQL Database, so this deploy, to SQL Server 2025, allows the other
        // platform, as the AppHost's does.
        using var dacpac = DacPackage.Load(ReadMetadata("DacpacPath"));
        new DacServices(master).Deploy(
            dacpac,
            DatabaseName,
            upgradeExisting: true,
            new DacDeployOptions { AllowIncompatiblePlatform = true },
            cancellationToken);
    }

    public ValueTask DisposeAsync() => container.DisposeAsync();

    private static string ReadMetadata(string key) =>
        typeof(SqlServerFixture).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(attribute => attribute.Key == key)?.Value
        ?? throw new InvalidOperationException($"The tests' assembly has no {key} metadata, which its csproj sets.");
}
