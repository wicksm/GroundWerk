using System.Reflection;
using Aspire.Hosting.Azure;
using GroundWerk.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// SQL Server 2025 at the specific tag in Directory.Build.props, never a moving one such as
// 2025-latest, since the integration tests run the same image and tag (AGENTS.md). The csproj
// writes the tag into the assembly's metadata. Only the tag is set here, so Aspire.Hosting.SqlServer
// keeps its own registry and image, mcr.microsoft.com and mssql/server, which the tests' image in
// Directory.Build.props matches. Port 14330, not 1433, so it can't clash with a SQL Server already
// installed. With no data volume and a session lifetime, each run starts a fresh container, and
// Aspire makes its password, so there's no secret to set up.
var sql = builder.AddSqlServer("sql", port: 14330)
    .WithImageTag(ReadMetadata("SqlServerImageTag"));

var database = sql.AddDatabase("groundwerk");

// The dacpac owns the schema (docs/adr/0017). It targets Azure SQL Database, so this deploy,
// to SQL Server 2025, allows the other platform.
var dacpac = builder.AddSqlProject<DatabaseProject>("dacpac")
    .WithConfigureDacDeployOptions(options => options.AllowIncompatiblePlatform = true)
    .WithReference(database);

// The Event Hubs emulator, with the organizations hub, which OutboxRelay sends to. As for SQL Server,
// only each tag from Directory.Build.props is set, so Aspire keeps its own registry and image,
// mcr.microsoft.com and azure-messaging/eventhubs-emulator, which the tests' image matches. Aspire
// accepts the emulator's license, and its connection string holds only the emulator's fixed
// placeholder key, so there's no sign-in and no secret to set up. Each endpoint gets a fixed port
// (AGENTS.md): 56720 for AMQP, rather than 5672, and 53000 for its health check, rather than 5300.
var eventHubs = builder.AddAzureEventHubs("eventhubs")
    .RunAsEmulator(emulator => emulator
        .WithImageTag(ReadMetadata("EventHubsEmulatorImageTag"))
        .WithHostPort(56720)
        .WithEndpoint("emulatorhealth", endpoint => endpoint.Port = 53000));
var organizationsHub = eventHubs.AddHub("organizations");

// RunAsEmulator adds an Azurite for the emulator to keep its state in, named after the Event Hubs
// resource, with no way to reach it from its callback. So this finds that resource and sets its tag,
// keeping Aspire's own registry and image, mcr.microsoft.com and azure-storage/azurite, which the
// tests' image matches, and a fixed port for each endpoint, rather than Azurite's 10000 to 10002.
var eventHubsStorage = builder.Resources.OfType<AzureStorageResource>().Single(resource => resource.Name == $"{eventHubs.Resource.Name}-storage");
builder.CreateResourceBuilder(new AzureStorageEmulatorResource(eventHubsStorage))
    .WithImageTag(ReadMetadata("AzuriteImageTag"))
    .WithBlobPort(10010)
    .WithQueuePort(10011)
    .WithTablePort(10012);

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

// OutboxRelay listens on no port, so it has none to fix.
builder.AddProject<Projects.GroundWerk_Workers_OutboxRelay>("outboxrelay")
    .WithEnvironment("DOTNET_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithReference(database)
    .WithReference(organizationsHub)
    .WaitForCompletion(dacpac)
    .WaitFor(organizationsHub);

await builder.Build().RunAsync();

// The csproj writes each value from Directory.Build.props into the assembly's metadata.
static string ReadMetadata(string key) =>
    typeof(DatabaseProject).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .SingleOrDefault(attribute => attribute.Key == key)?.Value
    ?? throw new InvalidOperationException($"The AppHost's assembly has no {key} metadata, which its csproj sets.");
