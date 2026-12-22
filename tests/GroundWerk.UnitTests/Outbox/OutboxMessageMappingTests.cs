using System.Text.RegularExpressions;
using GroundWerk.Infrastructure;
using GroundWerk.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GroundWerk.UnitTests.Outbox;

/// <summary>Reads EF Core's model of dbo.OutboxMessages without a database, and checks it against the dacpac.</summary>
public class OutboxMessageMappingTests
{
    private static IModel Model { get; } = ReadModel();

    private static IEntityType OutboxMessages => Model.FindEntityType(typeof(OutboxMessage))!;

    private static string Script { get; } = DatabaseFiles.Read("Tables", "OutboxMessages.sql");

    [Fact]
    public void MapsToTheOutboxMessagesTableInDbo()
    {
        Assert.Equal("OutboxMessages", OutboxMessages.GetTableName());
        Assert.Equal("dbo", OutboxMessages.GetSchema());
    }

    [Fact]
    public void MapsOnlyTheAgreedProperties()
    {
        var properties = OutboxMessages.GetProperties().Select(property => property.Name).Order();

        Assert.Equal(["Body", "CreatedAt", "EventId", "OrganizationId", "Position", "SentAt", "TraceParent", "TraceState", "Type"], properties);
    }

    [Theory]
    [InlineData(nameof(OutboxMessage.Position), "bigint", false)]
    [InlineData(nameof(OutboxMessage.EventId), "uniqueidentifier", false)]
    [InlineData(nameof(OutboxMessage.Type), "varchar(100)", false)]
    [InlineData(nameof(OutboxMessage.OrganizationId), "bigint", false)]
    [InlineData(nameof(OutboxMessage.Body), "nvarchar(max)", false)]
    [InlineData(nameof(OutboxMessage.TraceParent), "varchar(55)", true)]
    [InlineData(nameof(OutboxMessage.TraceState), "varchar(512)", true)]
    [InlineData(nameof(OutboxMessage.CreatedAt), "datetime2", false)]
    [InlineData(nameof(OutboxMessage.SentAt), "datetime2", true)]
    public void MapsEachColumnAsTheDacpacDefinesIt(string propertyName, string columnType, bool nullable)
    {
        var property = OutboxMessages.FindProperty(propertyName)!;

        Assert.Equal(propertyName, property.GetColumnName());
        Assert.Equal(columnType, property.GetColumnType());
        Assert.Equal(nullable, property.IsNullable);
        // The same column in OutboxMessages.sql, such as "Type varchar(100) NOT NULL".
        var column = new Regex($@"^\s*{propertyName}\s+{Regex.Escape(columnType)}(\s+IDENTITY\(1,\s*1\))?\s+(NOT\s+NULL|NULL),?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Match(Script);
        Assert.True(column.Success, $"OutboxMessages.sql has no column {propertyName} {columnType}.");
        Assert.Equal(nullable, column.Groups[2].Value.Equals("NULL", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void LimitsTheTextColumnsAsTheDacpacDoes()
    {
        Assert.Equal(100, OutboxMessages.FindProperty(nameof(OutboxMessage.Type))!.GetMaxLength());
        Assert.False(OutboxMessages.FindProperty(nameof(OutboxMessage.Type))!.IsUnicode());
        Assert.True(OutboxMessages.FindProperty(nameof(OutboxMessage.Body))!.IsUnicode());
        Assert.Equal(55, OutboxMessages.FindProperty(nameof(OutboxMessage.TraceParent))!.GetMaxLength());
        Assert.False(OutboxMessages.FindProperty(nameof(OutboxMessage.TraceParent))!.IsUnicode());
        Assert.Equal(512, OutboxMessages.FindProperty(nameof(OutboxMessage.TraceState))!.GetMaxLength());
        Assert.False(OutboxMessages.FindProperty(nameof(OutboxMessage.TraceState))!.IsUnicode());
    }

    [Fact]
    public void KeysOnTheEventIdWithANamedNonclusteredPrimaryKey()
    {
        var key = OutboxMessages.FindPrimaryKey()!;

        Assert.Equal([nameof(OutboxMessage.EventId)], key.Properties.Select(property => property.Name));
        Assert.Equal("PK_OutboxMessages", key.GetName());
        Assert.False(key.IsClustered());
        Assert.Equal(ValueGenerated.Never, OutboxMessages.FindProperty(nameof(OutboxMessage.EventId))!.ValueGenerated);
        Assert.Matches(@"CONSTRAINT\s+PK_OutboxMessages\s+PRIMARY\s+KEY\s+NONCLUSTERED\s*\(\s*EventId\s*\)", Script);
    }

    [Fact]
    public void ClustersOnThePositionWhichTheDatabaseGivesAsAnIdentity()
    {
        var position = OutboxMessages.FindProperty(nameof(OutboxMessage.Position))!;
        var key = Assert.Single(OutboxMessages.GetKeys(), key => !key.IsPrimaryKey());

        Assert.Equal(SqlServerValueGenerationStrategy.IdentityColumn, position.GetValueGenerationStrategy());
        Assert.Equal(ValueGenerated.OnAdd, position.ValueGenerated);
        Assert.Equal([nameof(OutboxMessage.Position)], key.Properties.Select(property => property.Name));
        Assert.Equal("UQ_OutboxMessages_Position", key.GetName());
        Assert.True(key.IsClustered());
        Assert.Matches(@"Position\s+bigint\s+IDENTITY\(1,\s*1\)", Script);
        Assert.Matches(@"CONSTRAINT\s+UQ_OutboxMessages_Position\s+UNIQUE\s+CLUSTERED\s*\(\s*Position\s*\)", Script);
    }

    [Fact]
    public void IndexesTheUnsentRowsByPosition()
    {
        var index = Assert.Single(OutboxMessages.GetIndexes());

        Assert.Equal("IX_OutboxMessages_Unsent", index.GetDatabaseName());
        Assert.Equal([nameof(OutboxMessage.Position)], index.Properties.Select(property => property.Name));
        Assert.Equal("[SentAt] IS NULL", index.GetFilter());
        Assert.Matches(@"CREATE\s+NONCLUSTERED\s+INDEX\s+IX_OutboxMessages_Unsent\s+ON\s+dbo\.OutboxMessages\s*\(\s*Position\s*\)\s+WHERE\s+SentAt\s+IS\s+NULL", Script);
    }

    private static IModel ReadModel()
    {
        // UseSqlServer with no connection string: the model needs the provider, not a database.
        var options = new DbContextOptionsBuilder<GroundWerkDbContext>().UseSqlServer().Options;
        using var context = new GroundWerkDbContext(options);
        return context.GetService<IDesignTimeModel>().Model;
    }
}
