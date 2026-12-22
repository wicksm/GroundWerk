using System.Diagnostics;
using System.Security.Cryptography;
using Azure.Messaging.EventHubs.Producer;
using GroundWerk.Workers.OutboxRelay;
using GroundWerk.Workers.OutboxRelay.Outbox;
using GroundWerk.Workers.OutboxRelay.Sending;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenTelemetry.Trace;
// The tests' namespace sits beside GroundWerk.Host, so Host alone means that namespace.
using GenericHost = Microsoft.Extensions.Hosting.Host;

namespace GroundWerk.UnitTests.OutboxRelay;

/// <summary>Builds OutboxRelay's host as Program.cs does, with connection strings that are never used.</summary>
public class OutboxRelayStartupTests
{
    [Fact]
    public async Task RegistersTheRelayWithItsConnectionStringsAndOptionsFromConfiguration()
    {
        var host = Build(new() { ["OutboxRelay:PollInterval"] = "00:00:05", ["OutboxRelay:BatchSize"] = "7" });
        await using var disposeHost = (IAsyncDisposable)host;

        Assert.IsType<SqlOutboxStore>(host.Services.GetRequiredService<IOutboxStore>());
        Assert.IsType<EventHubsEventSender>(host.Services.GetRequiredService<IEventSender>());
        Assert.NotNull(host.Services.GetRequiredService<OutboxRelayPass>());
        Assert.Single(host.Services.GetServices<IHostedService>(), service => service is OutboxRelayWorker);
        Assert.Equal("organizations", host.Services.GetRequiredService<EventHubProducerClient>().EventHubName);
        var options = host.Services.GetRequiredService<IOptions<OutboxRelayOptions>>().Value;
        Assert.Equal(TimeSpan.FromSeconds(5), options.PollInterval);
        Assert.Equal(7, options.BatchSize);
    }

    [Fact]
    public async Task PollsEverySecondForUpTo100EventsUnlessConfigurationSaysOtherwise()
    {
        var host = Build([]);
        await using var disposeHost = (IAsyncDisposable)host;

        var options = host.Services.GetRequiredService<IOptions<OutboxRelayOptions>>().Value;
        Assert.Equal(TimeSpan.FromSeconds(1), options.PollInterval);
        Assert.Equal(100, options.BatchSize);
    }

    [Fact]
    public async Task TracesTheRelayAndTheEventHubsSdkWithItsActivitySourceSwitchOn()
    {
        var host = Build([]);
        await using var disposeHost = (IAsyncDisposable)host;
        using var eventHubsSource = new ActivitySource("Azure.Messaging.EventHubs.EventHubProducerClient");

        Assert.NotNull(host.Services.GetRequiredService<TracerProvider>());

        Assert.True(AppContext.TryGetSwitch("Azure.Experimental.EnableActivitySource", out var on) && on);
        Assert.True(eventHubsSource.HasListeners());
        Assert.True(OutboxRelayTelemetry.ActivitySource.HasListeners());
    }

    [Theory]
    [InlineData("groundwerk")]
    [InlineData("organizations")]
    public async Task AMissingConnectionStringStopsTheRelayWithAMessageNamingIt(string name)
    {
        var host = Build(new() { [$"ConnectionStrings:{name}"] = null });
        await using var disposeHost = (IAsyncDisposable)host;

        var exception = Assert.Throws<InvalidOperationException>(() => host.Services.GetRequiredService<OutboxRelayPass>());
        Assert.Equal($"ConnectionStrings:{name} is missing, so the outbox relay can't start.", exception.Message);
    }

    [Theory]
    [InlineData("OutboxRelay:PollInterval", "00:00:00")]
    [InlineData("OutboxRelay:BatchSize", "0")]
    public async Task StartingRejectsAPollIntervalOrBatchSizeOfZero(string key, string value)
    {
        var host = Build(new() { [key] = value });
        await using var disposeHost = (IAsyncDisposable)host;

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));
    }

    private static IHost Build(Dictionary<string, string?> settings)
    {
        var builder = GenericHost.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:groundwerk"] = "Server=example.invalid;Database=groundwerk",
            // The key is made for each run, so nothing here looks like a secret. No client connects.
            ["ConnectionStrings:organizations"] =
                $"Endpoint=sb://example.invalid;SharedAccessKeyName=Test;SharedAccessKey={Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))};EntityPath=organizations",
        });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddOutboxRelay();
        return builder.Build();
    }
}
