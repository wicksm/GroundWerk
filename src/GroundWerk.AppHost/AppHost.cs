using System.Reflection;
using GroundWerk.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// SQL Server 2025 at the specific tag in Directory.Build.props, never a moving one such as
// 2025-latest, since the integration tests run the same image and tag (AGENTS.md). The csproj
// writes the tag into the assembly's metadata. Only the tag is set here, so Aspire.Hosting.SqlServer
// keeps its own registry and image, mcr.microsoft.com and mssql/server, which the tests' image in
// Directory.Build.props matches. Port 14330, not 1433, so it can't clash with a SQL Server already
// installed. With no data volume and a session lifetime, each run starts a fresh container, and
// Aspire makes its password, so there's no secret to set up.
var sqlServerImageTag = typeof(DatabaseProject).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
    .SingleOrDefault(attribute => attribute.Key == "SqlServerImageTag")?.Value
    ?? throw new InvalidOperationException("The AppHost's assembly has no SqlServerImageTag metadata, which its csproj sets.");
var sql = builder.AddSqlServer("sql", port: 14330)
    .WithImageTag(sqlServerImageTag);

var database = sql.AddDatabase("groundwerk");

// The dacpac owns the schema (docs/adr/0017). It targets Azure SQL Database, so this deploy,
// to SQL Server 2025, allows the other platform.
var dacpac = builder.AddSqlProject<DatabaseProject>("dacpac")
    .WithConfigureDacDeployOptions(options => options.AllowIncompatiblePlatform = true)
    .WithReference(database);

builder.AddProject<Projects.GroundWerk_Host>("api")
    .WithEnvironment("Role", "api")
    .WithReference(database)
    .WaitForCompletion(dacpac)
    .WithHttpHealthCheck("/health");

builder.AddProject<Projects.GroundWerk_Host>("jobs", launchProfileName: null)
    // A fixed port, like api's 5291, so every run uses the same ports (AGENTS.md).
    .WithHttpEndpoint(port: 5292)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithEnvironment("Role", "jobs")
    .WithReference(database)
    .WaitForCompletion(dacpac)
    .WithHttpHealthCheck("/health");

await builder.Build().RunAsync();
