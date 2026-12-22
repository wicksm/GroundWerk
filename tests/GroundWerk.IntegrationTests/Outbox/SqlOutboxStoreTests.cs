using GroundWerk.Workers.OutboxRelay.Outbox;
using Microsoft.Extensions.Time.Testing;

namespace GroundWerk.IntegrationTests.Outbox;

/// <summary>
/// Runs OutboxRelay's SQL against the container's database. Other tests leave unsent rows there too,
/// so each test inserts its own and checks only those.
/// </summary>
public class SqlOutboxStoreTests(SqlServerFixture sqlServer)
{
    private static readonly DateTime CreatedAt = new(2026, 12, 22, 13, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ReadsTheUnsentRowsInTheOrderTheyWereInserted()
    {
        // Version 4 IDs, in no order of their own, so only Position can put them in insert order.
        Guid[] eventIds = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        foreach (var (eventId, index) in eventIds.Select((eventId, index) => (eventId, index)))
        {
            await OutboxRow.InsertAsync(sqlServer.ConnectionString, eventId, 9000 + index, index == 0 ? null : "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01", CreatedAt);
        }

        var store = new SqlOutboxStore(sqlServer.ConnectionString, new FakeTimeProvider());
        var unsent = await store.ReadUnsentAsync(int.MaxValue, TestContext.Current.CancellationToken);

        var mine = unsent.Where(outboxEvent => eventIds.Contains(outboxEvent.EventId)).ToList();
        Assert.Equal(eventIds, mine.Select(outboxEvent => outboxEvent.EventId));
        Assert.Equal([9000L, 9001L, 9002L], mine.Select(outboxEvent => outboxEvent.OrganizationId));
        Assert.All(mine, outboxEvent => Assert.Equal("organization.created.v1", outboxEvent.Type));
        Assert.Equal($$"""{"eventId":"{{eventIds[0]}}"}""", mine[0].Body);
        Assert.Null(mine[0].TraceParent);
        Assert.Equal("00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01", mine[1].TraceParent);
        Assert.Null(mine[1].TraceState);
    }

    [Fact]
    public async Task ReadsNoMoreRowsThanItIsAskedFor()
    {
        await OutboxRow.InsertAsync(sqlServer.ConnectionString, Guid.NewGuid(), 9100, null, CreatedAt);
        await OutboxRow.InsertAsync(sqlServer.ConnectionString, Guid.NewGuid(), 9101, null, CreatedAt);
        var store = new SqlOutboxStore(sqlServer.ConnectionString, new FakeTimeProvider());

        var unsent = await store.ReadUnsentAsync(1, TestContext.Current.CancellationToken);

        Assert.Single(unsent);
    }

    [Fact]
    public async Task MarksARowSentAtTheClocksTimeSoNoLaterReadReturnsIt()
    {
        Guid[] eventIds = [Guid.NewGuid(), Guid.NewGuid()];
        await OutboxRow.InsertAsync(sqlServer.ConnectionString, eventIds[0], 9200, null, CreatedAt);
        await OutboxRow.InsertAsync(sqlServer.ConnectionString, eventIds[1], 9201, null, CreatedAt);
        var sentAt = new DateTimeOffset(2026, 12, 22, 13, 0, 1, TimeSpan.Zero);
        var time = new FakeTimeProvider(sentAt);
        var store = new SqlOutboxStore(sqlServer.ConnectionString, time);

        await store.MarkSentAsync(eventIds[0], TestContext.Current.CancellationToken);

        var unsent = await store.ReadUnsentAsync(int.MaxValue, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(unsent, outboxEvent => outboxEvent.EventId == eventIds[0]);
        Assert.Contains(unsent, outboxEvent => outboxEvent.EventId == eventIds[1]);
        Assert.Equal(sentAt.UtcDateTime, (await OutboxRow.ReadAsync(sqlServer.ConnectionString, eventIds[0])).SentAt);
        Assert.Null((await OutboxRow.ReadAsync(sqlServer.ConnectionString, eventIds[1])).SentAt);

        // Marking it again, as a resend's mark would, keeps the time it was first marked.
        time.Advance(TimeSpan.FromMinutes(1));
        await store.MarkSentAsync(eventIds[0], TestContext.Current.CancellationToken);
        Assert.Equal(sentAt.UtcDateTime, (await OutboxRow.ReadAsync(sqlServer.ConnectionString, eventIds[0])).SentAt);
    }
}
