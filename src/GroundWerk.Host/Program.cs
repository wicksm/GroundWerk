using GroundWerk.Host;
using GroundWerk.Telemetry;

var builder = WebApplication.CreateBuilder(args);
var role = HostRoleParser.Parse(builder.Configuration["Role"]);

builder.AddTelemetry();
builder.Services.AddHealthChecks();

var app = builder.Build();

HostLog.Starting(app.Logger, HostVersion.Current, role);

app.MapHealthChecks("/health");

var roleName = role.ToString().ToLowerInvariant();
app.MapGet("/version", () => new { version = HostVersion.Current, role = roleName });

await app.RunAsync();
