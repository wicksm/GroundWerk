using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Networks;
using Testcontainers.Azurite;
using Testcontainers.EventHubs;

namespace GroundWerk.IntegrationTests;

/// <summary>
/// Starts the Event Hubs emulator, with the organizations hub, and the Azurite it keeps its state in,
/// from the images and tags the AppHost runs, on a network of their own. Disposing it removes both,
/// and Testcontainers' Ryuk container removes them if the run dies first.
/// </summary>
public sealed class EventHubsFixture : IAsyncLifetime
{
    public const string HubName = "organizations";

    private const string AzuriteAlias = "azurite";

    private readonly INetwork network;
    private readonly AzuriteContainer azurite;
    private readonly EventHubsContainer eventHubs;

    public EventHubsFixture()
    {
        network = new NetworkBuilder().Build();
        azurite = new AzuriteBuilder(TestMetadata.Read("AzuriteImage"))
            .WithNetwork(network)
            .WithNetworkAliases(AzuriteAlias)
            .Build();
        eventHubs = new EventHubsBuilder(TestMetadata.Read("EventHubsEmulatorImage"))
            // As Aspire does for the AppHost's emulator.
            .WithAcceptLicenseAgreement(true)
            // One partition, as the AppHost's hub has, so every event can be read from partition 0.
            .WithConfigurationBuilder(EventHubsServiceConfiguration.Create().WithEntity(HubName, 1))
            .WithAzuriteContainer(network, azurite, AzuriteAlias)
            .Build();
    }

    /// <summary>
    /// The emulator's connection string, at Testcontainers' Hostname and mapped port, never
    /// localhost, since Docker runs outside the tests' own container (AGENTS.md). Its key is the
    /// emulator's fixed placeholder, not a secret.
    /// </summary>
    public string ConnectionString => eventHubs.GetConnectionString();

    // Starting the emulator starts the network and Azurite first, which it depends on.
    public async ValueTask InitializeAsync() =>
        await eventHubs.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        await eventHubs.DisposeAsync();
        await azurite.DisposeAsync();
        await network.DisposeAsync();
    }
}
