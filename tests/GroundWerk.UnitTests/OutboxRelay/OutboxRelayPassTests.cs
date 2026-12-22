using System.Diagnostics;
using GroundWerk.UnitTests.Fakes;
using GroundWerk.Workers.OutboxRelay;
using GroundWerk.Workers.OutboxRelay.Outbox;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;

namespace GroundWerk.UnitTests.OutboxRelay;

[Collection(OutboxRelayActivities.Name)]
public sealed class OutboxRelayPassTests : IDisposable
{
    private const string TraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";

    private readonly List<string> log = [];
    private readonly List<Activity> activities = [];
    private readonly ActivityListener listener;

    public OutboxRelayPassTests()
    {
        listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == OutboxRelayTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (activities)
                {
                    activities.Add(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
    }

    [Fact]
    public async Task SendsTheUnsentEventsOldestFirst()
    {
        var (first, second, third) = (OutboxEvents.Numbered(1), OutboxEvents.Numbered(2), OutboxEvents.Numbered(3));
        var store = new FakeOutboxStore(log, first, second, third);
        var sender = new FakeEventSender(log);

        var sent = await CreatePass(store, sender).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(3, sent);
        Assert.Equal([first, second, third], sender.Sent);
        Assert.Empty(store.Unsent);
    }

    [Fact]
    public async Task MarksEachEventSentOnlyAfterItsSend()
    {
        var (first, second) = (OutboxEvents.Numbered(1), OutboxEvents.Numbered(2));
        var store = new FakeOutboxStore(log, first, second);

        await CreatePass(store, new FakeEventSender(log)).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["read", $"send:{first.EventId}", $"mark:{first.EventId}", $"send:{second.EventId}", $"mark:{second.EventId}"], log);
    }

    [Fact]
    public async Task ReadsNoMoreThanTheBatchSizeEachPass()
    {
        var store = new FakeOutboxStore(log, OutboxEvents.Numbered(1), OutboxEvents.Numbered(2), OutboxEvents.Numbered(3));
        var sender = new FakeEventSender(log);
        var pass = CreatePass(store, sender, batchSize: 2);

        Assert.Equal(2, await pass.RunAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, await pass.RunAsync(TestContext.Current.CancellationToken));
        Assert.Equal([1, 2, 3], sender.Sent.Select(outboxEvent => outboxEvent.OrganizationId - 100));
    }

    [Fact]
    public async Task AFailedSendLeavesTheEventUnmarkedAndStopsThePass()
    {
        var (first, second, third) = (OutboxEvents.Numbered(1), OutboxEvents.Numbered(2), OutboxEvents.Numbered(3));
        var store = new FakeOutboxStore(log, first, second, third);
        var sender = new FakeEventSender(log) { FailNextSend = { second.EventId } };
        var pass = CreatePass(store, sender);

        var sent = await pass.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, sent);
        Assert.Equal(["read", $"send:{first.EventId}", $"mark:{first.EventId}", $"send:{second.EventId}"], log);
        Assert.Equal([second, third], store.Unsent);

        // The next pass sends the failed event first, then the one behind it.
        Assert.Equal(2, await pass.RunAsync(TestContext.Current.CancellationToken));
        Assert.Equal([first, second, third], sender.Sent);
        Assert.Empty(store.Unsent);
    }

    [Fact]
    public async Task AFailedMarkStopsThePassAndTheNextPassSendsTheEventAgain()
    {
        var (first, second) = (OutboxEvents.Numbered(1), OutboxEvents.Numbered(2));
        var store = new FakeOutboxStore(log, first, second) { FailNextMark = { first.EventId } };
        var sender = new FakeEventSender(log);
        var pass = CreatePass(store, sender);

        Assert.Equal(0, await pass.RunAsync(TestContext.Current.CancellationToken));
        Assert.Equal([first], sender.Sent);
        Assert.Equal([first, second], store.Unsent);

        Assert.Equal(2, await pass.RunAsync(TestContext.Current.CancellationToken));
        Assert.Equal([first, first, second], sender.Sent);
        Assert.Empty(store.Unsent);
    }

    [Fact]
    public async Task AnEmptyPollSendsNothingAndStartsNoActivity()
    {
        var store = new FakeOutboxStore(log);
        var sender = new FakeEventSender(log);

        var sent = await CreatePass(store, sender).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, sent);
        Assert.Equal(["read"], log);
        Assert.Empty(sender.Sent);
        Assert.Empty(activities);
    }

    [Fact]
    public async Task ReadsTheOutboxWithInstrumentationSuppressedAndMarksWithItOn()
    {
        var store = new FakeOutboxStore(log, OutboxEvents.Numbered(1));

        await CreatePass(store, new FakeEventSender(log)).RunAsync(TestContext.Current.CancellationToken);

        // So the poll's SELECT records no SQL span, and the mark's UPDATE does, under the send.
        Assert.Equal([true], store.SuppressedDuringRead);
        Assert.Equal([false], store.SuppressedDuringMark);
    }

    [Fact]
    public async Task EachSendIsAProducerActivityInTheTraceOfTheStoredTraceparentWithItsMarkInside()
    {
        var outboxEvent = OutboxEvents.Numbered(1, TraceParent, "groundwerk=1");
        var store = new FakeOutboxStore(log, outboxEvent);

        await CreatePass(store, new FakeEventSender(log)).RunAsync(TestContext.Current.CancellationToken);

        var activity = Assert.Single(activities);
        Assert.Equal("send organizations", activity.DisplayName);
        Assert.Equal(ActivityKind.Producer, activity.Kind);
        Assert.Equal("0af7651916cd43dd8448eb211c80319c", activity.TraceId.ToHexString());
        Assert.Equal("b7ad6b7169203331", activity.ParentSpanId.ToHexString());
        Assert.True(activity.HasRemoteParent);
        Assert.Equal("groundwerk=1", activity.TraceStateString);
        Assert.Equal("eventhubs", activity.GetTagItem("messaging.system"));
        Assert.Equal("send", activity.GetTagItem("messaging.operation.type"));
        Assert.Equal("organizations", activity.GetTagItem("messaging.destination.name"));
        Assert.Equal(outboxEvent.EventId.ToString(), activity.GetTagItem("messaging.message.id"));
        Assert.Equal(ActivityStatusCode.Unset, activity.Status);
        Assert.Equal([activity.TraceId], store.TraceDuringMark);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not a traceparent")]
    public async Task AnEventWithNoUsableTraceparentStartsATraceOfItsOwn(string? traceParent)
    {
        var store = new FakeOutboxStore(log, OutboxEvents.Numbered(1, traceParent));

        await CreatePass(store, new FakeEventSender(log)).RunAsync(TestContext.Current.CancellationToken);

        var activity = Assert.Single(activities);
        Assert.Equal(default, activity.ParentSpanId);
        Assert.False(activity.HasRemoteParent);
    }

    [Fact]
    public async Task AFailedSendOrMarkMarksItsActivityAsAnError()
    {
        var (first, second) = (OutboxEvents.Numbered(1, TraceParent), OutboxEvents.Numbered(2, TraceParent));
        var store = new FakeOutboxStore(log, first, second) { FailNextMark = { second.EventId } };
        var sender = new FakeEventSender(log) { FailNextSend = { first.EventId } };
        var pass = CreatePass(store, sender);

        await pass.RunAsync(TestContext.Current.CancellationToken);
        await pass.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(3, activities.Count);
        Assert.Equal([ActivityStatusCode.Error, ActivityStatusCode.Unset, ActivityStatusCode.Error], activities.Select(activity => activity.Status));
        Assert.All(activities.Where(activity => activity.Status == ActivityStatusCode.Error), activity =>
            Assert.Single(activity.Events, activityEvent => activityEvent.Name == "exception"));
    }

    [Fact]
    public async Task LogsEachSentEventAndEachFailureByItsIds()
    {
        var (first, second, third) = (OutboxEvents.Numbered(1), OutboxEvents.Numbered(2), OutboxEvents.Numbered(3));
        var store = new FakeOutboxStore(log, first, second, third) { FailNextMark = { second.EventId } };
        var sender = new FakeEventSender(log) { FailNextSend = { third.EventId } };
        var logger = new FakeLogger<OutboxRelayPass>();
        var pass = CreatePass(store, sender, logger: logger);

        await pass.RunAsync(TestContext.Current.CancellationToken);
        await pass.RunAsync(TestContext.Current.CancellationToken);

        var records = logger.Collector.GetSnapshot();
        Assert.Equal(["Sent", "MarkFailed", "Sent", "SendFailed"], records.Select(record => record.Id.Name));
        Assert.Equal([LogLevel.Information, LogLevel.Warning, LogLevel.Information, LogLevel.Warning], records.Select(record => record.Level));
        Assert.Equal([first.EventId, second.EventId, second.EventId, third.EventId], records.Select(record => Guid.Parse(record.GetStructuredStateValue("EventId")!)));
        Assert.Equal(["101", "102", "102", "103"], records.Select(record => record.GetStructuredStateValue("OrganizationId")));
        Assert.All(records.Where(record => record.Level == LogLevel.Warning), record => Assert.IsType<InvalidOperationException>(record.Exception));
    }

    public void Dispose() => listener.Dispose();

    private static OutboxRelayPass CreatePass(IOutboxStore store, FakeEventSender sender, int batchSize = 100, FakeLogger<OutboxRelayPass>? logger = null) =>
        new(store, sender, Options.Create(new OutboxRelayOptions { BatchSize = batchSize }), (ILogger<OutboxRelayPass>?)logger ?? NullLogger<OutboxRelayPass>.Instance);
}
