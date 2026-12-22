using Microsoft.Extensions.Options;

namespace GroundWerk.Workers.OutboxRelay;

/// <summary>Runs a pass over the outbox once each poll interval, until the host stops.</summary>
public sealed class OutboxRelayWorker(OutboxRelayPass pass, IOptions<OutboxRelayOptions> options, TimeProvider timeProvider, ILogger<OutboxRelayWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollInterval, timeProvider);
        do
        {
            try
            {
                await pass.RunAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Such as SQL Server being unreachable. The events stay in the outbox for the next poll.
                OutboxRelayLog.PollFailed(logger, exception);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
