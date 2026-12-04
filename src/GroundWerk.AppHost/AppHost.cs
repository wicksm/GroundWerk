using GroundWerk.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// SQL Server 2025 at a specific tag, never a moving one such as 2025-latest, since container
// tests run the AppHost's image and tag (AGENTS.md). The tag is from MCR's list at
// https://mcr.microsoft.com/v2/mssql/server/tags/list. Port 14330, not 1433, so it can't clash
// with a SQL Server already installed. With no data volume and a session lifetime, each run
// starts a fresh container, and Aspire makes its password, so there's no secret to set up.
var sql = builder.AddSqlServer("sql", port: 14330)
    .WithImageTag("2025-CU11-ubuntu-24.04");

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
