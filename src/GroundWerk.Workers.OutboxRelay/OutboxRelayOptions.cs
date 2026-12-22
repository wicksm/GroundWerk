namespace GroundWerk.Workers.OutboxRelay;

/// <summary>How often OutboxRelay polls the outbox, and how many unsent events each poll reads, from the OutboxRelay section.</summary>
public sealed class OutboxRelayOptions
{
    public const string Section = "OutboxRelay";

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(1);

    public int BatchSize { get; set; } = 100;
}
