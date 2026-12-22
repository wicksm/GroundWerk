using System.Diagnostics;
using System.Text.Json;
using GroundWerk.Application;
using GroundWerk.Contracts.Organizations;
using GroundWerk.Infrastructure;
using GroundWerk.Infrastructure.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace GroundWerk.UnitTests.Outbox;

/// <summary>
/// Adds events through the IOutbox that AddPersistence registers, and reads what it added to the
/// DbContext, without a database: nothing here saves.
/// </summary>
public sealed class OutboxWriterTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);

    private static readonly OrganizationCreated Created = new(
        Guid.Parse("01940000-0000-7000-8000-000000000001"),
        42,
        "Example Organization",
        "Active",
        new DateTime(2026, 12, 22, 9, 59, 0, DateTimeKind.Utc));

    private readonly ServiceProvider provider;
    private readonly IServiceScope scope;

    public OutboxWriterTests()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        // A connection string that's never used, since nothing here reaches SQL.
        services.AddPersistence("Server=example.invalid;Database=groundwerk");
        provider = services.BuildServiceProvider();
        scope = provider.CreateScope();
    }

    private IOutbox Outbox => scope.ServiceProvider.GetRequiredService<IOutbox>();

    private GroundWerkDbContext Context => scope.ServiceProvider.GetRequiredService<GroundWerkDbContext>();

    [Fact]
    public void AddsTheEventToTheUnitOfWorksDbContextAsJsonUnderItsTypeName()
    {
        Outbox.Add(Created);

        var message = Assert.Single(Context.ChangeTracker.Entries<OutboxMessage>()).Entity;
        Assert.Equal(Created.EventId, message.EventId);
        Assert.Equal("organization.created.v1", message.Type);
        Assert.Equal(42, message.OrganizationId);
        Assert.Equal(Now.UtcDateTime, message.CreatedAt);
        Assert.Null(message.SentAt);
        Assert.Same(Context, scope.ServiceProvider.GetRequiredService<IUnitOfWork>());

        using var body = JsonDocument.Parse(message.Body);
        Assert.Equal(["createdAt", "eventId", "name", "organizationId", "status"], body.RootElement.EnumerateObject().Select(property => property.Name).Order());
        Assert.Equal(Created.EventId, body.RootElement.GetProperty("eventId").GetGuid());
        Assert.Equal(42, body.RootElement.GetProperty("organizationId").GetInt64());
        Assert.Equal("Example Organization", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("Active", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("2026-12-22T09:59:00Z", body.RootElement.GetProperty("createdAt").GetString());
    }

    [Fact]
    public void KeepsTheCurrentActivitysTraceContextSoTheSendJoinsItsTrace()
    {
        using var source = new ActivitySource($"{nameof(OutboxWriterTests)}.{Guid.NewGuid():N}");
        using var listener = new ActivityListener
        {
            ShouldListenTo = activitySource => activitySource == source,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        using var activity = source.StartActivity("save")!;
        activity.TraceStateString = "groundwerk=1";

        Outbox.Add(Created);

        var message = Assert.Single(Context.ChangeTracker.Entries<OutboxMessage>()).Entity;
        Assert.Equal(activity.Id, message.TraceParent);
        Assert.StartsWith($"00-{activity.TraceId}-{activity.SpanId}-", message.TraceParent, StringComparison.Ordinal);
        Assert.Equal("groundwerk=1", message.TraceState);
    }

    [Fact]
    public void KeepsNoTraceContextWithoutACurrentActivity()
    {
        Activity.Current = null;

        Outbox.Add(Created);

        var message = Assert.Single(Context.ChangeTracker.Entries<OutboxMessage>()).Entity;
        Assert.Null(message.TraceParent);
        Assert.Null(message.TraceState);
    }

    public void Dispose()
    {
        scope.Dispose();
        provider.Dispose();
    }
}
