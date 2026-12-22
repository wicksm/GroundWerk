using System.Diagnostics;

namespace GroundWerk.Workers.OutboxRelay;

/// <summary>The names OutboxRelay's traces use, and the activity source its sends start from.</summary>
public static class OutboxRelayTelemetry
{
    public const string ActivitySourceName = "GroundWerk.Workers.OutboxRelay";

    /// <summary>
    /// The AppContext switch that turns on the Azure SDK's ActivitySource support, which is
    /// experimental, so the Event Hubs SDK's spans reach OpenTelemetry.
    /// </summary>
    public const string AzureActivitySourceSwitch = "Azure.Experimental.EnableActivitySource";

    /// <summary>Every activity source of the Event Hubs SDK, such as its producer client's.</summary>
    public const string EventHubsActivitySources = "Azure.Messaging.EventHubs.*";

    public static ActivitySource ActivitySource { get; } = new(ActivitySourceName);
}
