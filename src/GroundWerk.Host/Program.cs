using GroundWerk.Application;
using GroundWerk.Host;
using GroundWerk.Host.Organizations;
using GroundWerk.Infrastructure;
using GroundWerk.Telemetry;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);
var role = HostRoleParser.Parse(builder.Configuration["Role"]);

builder.AddTelemetry();
// A request's trace carries on into the SQL commands it runs.
builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddSqlClientInstrumentation());
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
// A body that can't be read is the client's error, not the server's.
builder.Services.AddExceptionHandler(options => options.StatusCodeSelector = exception =>
    exception is BadHttpRequestException badRequest ? badRequest.StatusCode : StatusCodes.Status500InternalServerError);
builder.Services.AddSingleton(TimeProvider.System);

// Both roles call the same handlers, so both get persistence. The DbContext is only made when a
// handler needs it, so a role starts, and answers /health, without reaching SQL.
builder.Services.AddApplication();
builder.Services.AddPersistence(builder.Configuration.GetConnectionString("groundwerk"));

var app = builder.Build();

HostLog.Starting(app.Logger, HostVersion.Current, role);

// Errors, a bad request's included, answer with problem details.
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapHealthChecks("/health");

var roleName = role.ToString().ToLowerInvariant();
app.MapGet("/version", () => new { version = HostVersion.Current, role = roleName });

if (role == HostRole.Api)
{
    app.MapOrganizationEndpoints();
}

await app.RunAsync();
