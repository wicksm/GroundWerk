using Azure.Messaging.EventHubs.Producer;
using GroundWerk.Telemetry;
using GroundWerk.Workers.OutboxRelay.Outbox;
using GroundWerk.Workers.OutboxRelay.Sending;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenTelemetry.Trace;

namespace GroundWerk.Workers.OutboxRelay;

public static class OutboxRelayHostBuilderExtensions
{
    /// <summary>The connection string of the database whose outbox the relay reads.</summary>
    public const string DatabaseConnectionName = "groundwerk";

    /// <summary>
    /// Sets up telemetry as the Host does, and registers the relay, which polls the database's outbox
    /// and sends its events to the organizations event hub. Each connection string is read only when
    /// the relay first needs it.
    /// </summary>
    public static TBuilder AddOutboxRelay<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        // The Azure SDK starts its spans from an ActivitySource only with this switch on, which is
        // experimental, so the Event Hubs SDK's send span sits under the relay's in the trace. It must be
        // on before the SDK's first client is made.
        AppContext.SetSwitch(OutboxRelayTelemetry.AzureActivitySourceSwitch, true);

        builder.AddTelemetry();
        // The relay's own sends, the Event Hubs SDK's spans under them, and the SQL commands they run.
        builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing
            .AddSource(OutboxRelayTelemetry.ActivitySourceName)
            .AddSource(OutboxRelayTelemetry.EventHubsActivitySources)
            .AddSqlClientInstrumentation());

        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddOptions<OutboxRelayOptions>()
            .Bind(builder.Configuration.GetSection(OutboxRelayOptions.Section))
            .Validate(
                options => options.PollInterval > TimeSpan.Zero && options.BatchSize > 0,
                $"{OutboxRelayOptions.Section}:PollInterval and {OutboxRelayOptions.Section}:BatchSize must both be more than zero.")
            .ValidateOnStart();

        builder.Services.AddSingleton<IOutboxStore>(provider => new SqlOutboxStore(
            ReadConnectionString(provider, DatabaseConnectionName),
            provider.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton(provider => new EventHubProducerClient(
            ReadConnectionString(provider, OutboxRelayPass.EventHubName),
            OutboxRelayPass.EventHubName));
        builder.Services.AddSingleton<IEventSender, EventHubsEventSender>();
        builder.Services.AddSingleton<OutboxRelayPass>();
        builder.Services.AddHostedService<OutboxRelayWorker>();

        return builder;
    }

    private static string ReadConnectionString(IServiceProvider provider, string name) =>
        provider.GetRequiredService<IConfiguration>().GetConnectionString(name)
        ?? throw new InvalidOperationException($"ConnectionStrings:{name} is missing, so the outbox relay can't start.");
}
