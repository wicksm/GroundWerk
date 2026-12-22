using GroundWerk.UnitTests.Fakes;
using GroundWerk.Workers.OutboxRelay;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GroundWerk.UnitTests.OutboxRelay;

[Collection(OutboxRelayActivities.Name)]
public class OutboxRelayWorkerTests
{
    [Fact]
    public async Task PollsOncePerIntervalAndKeepsPollingAfterAFailedRead()
    {
        var log = new List<string>();
        var outboxEvent = OutboxEvents.Numbered(1);
        var store = new FakeOutboxStore(log, outboxEvent) { FailingReads = 1 };
        var sender = new FakeEventSender(log);
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 11, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new OutboxRelayOptions { PollInterval = TimeSpan.FromSeconds(5) });
        var logger = new FakeLogger<OutboxRelayWorker>();
        using var worker = new OutboxRelayWorker(
            new OutboxRelayPass(store, sender, options, NullLogger<OutboxRelayPass>.Instance), options, time, logger);

        // The worker runs its polls on a thread of its own, so the test waits for what each one does.
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => logger.Collector.Count == 1);

        // The first poll's read failed, so it sent nothing and logged why.
        Assert.Equal(1, store.Reads);
        Assert.Empty(sender.Sent);
        var failed = Assert.Single(logger.Collector.GetSnapshot());
        Assert.Equal("PollFailed", failed.Id.Name);
        Assert.Equal(LogLevel.Error, failed.Level);

        // Nothing more until the interval has passed.
        time.Advance(TimeSpan.FromSeconds(4));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(1, store.Reads);

        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => store.Reads == 2);
        await WaitUntilAsync(() => store.Unsent.Count == 0);
        Assert.Equal([outboxEvent], sender.Sent);

        await worker.StopAsync(TestContext.Current.CancellationToken);
        Assert.True(worker.ExecuteTask!.IsCompleted);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}
