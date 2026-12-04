using System.Globalization;
using System.Text.RegularExpressions;
using GroundWerk.Domain.Organizations;
using GroundWerk.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GroundWerk.UnitTests.Organizations;

/// <summary>Reads EF Core's model of dbo.Organizations without a database, and checks it against the dacpac.</summary>
public partial class OrganizationMappingTests
{
    private static IModel Model { get; } = ReadModel(context => context.GetService<IDesignTimeModel>().Model);

    // The runtime model, which holds each property's type mapping, its converter included.
    private static IModel RuntimeModel { get; } = ReadModel(context => context.Model);

    private static IEntityType Organizations => Model.FindEntityType(typeof(Organization))!;

    [Fact]
    public void MapsToTheOrganizationsTableInDbo()
    {
        Assert.Equal("Organizations", Organizations.GetTableName());
        Assert.Equal("dbo", Organizations.GetSchema());
    }

    [Fact]
    public void MapsOnlyTheAgreedProperties()
    {
        var properties = Organizations.GetProperties().Select(property => property.Name).Order();

        Assert.Equal(["CreatedAt", "Id", "Name", "RowVersion", "Status", "UpdatedAt"], properties);
    }

    [Theory]
    [InlineData(nameof(Organization.Id), "bigint")]
    [InlineData(nameof(Organization.Name), "nvarchar(200)")]
    [InlineData(nameof(Organization.Status), "varchar(20)")]
    [InlineData(nameof(Organization.CreatedAt), "datetime2")]
    [InlineData(nameof(Organization.UpdatedAt), "datetime2")]
    [InlineData(nameof(Organization.RowVersion), "rowversion")]
    public void MapsEachColumnAsTheDacpacDefinesItAndNotNull(string propertyName, string columnType)
    {
        var property = Organizations.FindProperty(propertyName)!;

        Assert.Equal(propertyName, property.GetColumnName());
        Assert.Equal(columnType, property.GetColumnType());
        Assert.False(property.IsNullable);
    }

    [Fact]
    public void KeysOnIdWithANamedPrimaryKey()
    {
        var key = Organizations.FindPrimaryKey()!;

        Assert.Equal([nameof(Organization.Id)], key.Properties.Select(property => property.Name));
        Assert.Equal("PK_Organizations", key.GetName());
    }

    [Fact]
    public void LimitsTheNameTo200UnicodeCharacters()
    {
        var name = Organizations.FindProperty(nameof(Organization.Name))!;

        Assert.Equal(200, name.GetMaxLength());
        Assert.True(name.IsUnicode());
    }

    [Fact]
    public void StoresTheStatusAsTextOfUpTo20Characters()
    {
        var status = Organizations.FindProperty(nameof(Organization.Status))!;

        Assert.Equal(typeof(string), status.GetProviderClrType());
        var runtimeStatus = RuntimeModel.FindEntityType(typeof(Organization))!.FindProperty(nameof(Organization.Status))!;
        Assert.Equal("Inactive", runtimeStatus.GetTypeMapping().Converter!.ConvertToProvider(OrganizationStatus.Inactive));
        Assert.Equal(20, status.GetMaxLength());
        Assert.False(status.IsUnicode());
    }

    [Fact]
    public void TakesIdsFromTheOrganizationIdsSequenceWithHiLoFrom1InBlocksOf10()
    {
        var id = Organizations.FindProperty(nameof(Organization.Id))!;

        Assert.Equal(SqlServerValueGenerationStrategy.SequenceHiLo, id.GetValueGenerationStrategy());
        Assert.Equal("OrganizationIds", id.GetHiLoSequenceName());
        Assert.Equal("dbo", id.GetHiLoSequenceSchema());
        var sequence = Model.FindSequence("OrganizationIds", "dbo")!;
        Assert.Equal(typeof(long), sequence.Type);
        Assert.Equal(1, sequence.StartValue);
        Assert.Equal(10, sequence.IncrementBy);
    }

    [Fact]
    public void TheDacpacSequenceStartsAndIncrementsAsTheModelDoes()
    {
        var script = ReadDatabaseFile("Sequences", "OrganizationIds.sql");
        var sequence = Model.FindSequence("OrganizationIds", "dbo")!;

        var startWith = StartWith().Match(script);
        var incrementBy = IncrementBy().Match(script);

        Assert.True(startWith.Success, "OrganizationIds.sql has no START WITH.");
        Assert.True(incrementBy.Success, "OrganizationIds.sql has no INCREMENT BY.");
        Assert.Equal(sequence.StartValue, long.Parse(startWith.Groups[1].Value, CultureInfo.InvariantCulture));
        Assert.Equal(sequence.IncrementBy, int.Parse(incrementBy.Groups[1].Value, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void TheDacpacStatusCheckListsExactlyTheStatusNames()
    {
        var script = ReadDatabaseFile("Tables", "Organizations.sql");

        var check = StatusCheck().Match(script);

        Assert.True(check.Success, "Organizations.sql has no CHECK (Status IN (...)).");
        var listed = QuotedName().Matches(check.Groups[1].Value).Select(name => name.Groups[1].Value).Order();
        Assert.Equal(Enum.GetNames<OrganizationStatus>().Order(), listed);
    }

    [Fact]
    public void UsesTheRowVersionAsTheConcurrencyToken()
    {
        var rowVersion = Organizations.FindProperty(nameof(Organization.RowVersion))!;

        Assert.True(rowVersion.IsConcurrencyToken);
        Assert.Equal(ValueGenerated.OnAddOrUpdate, rowVersion.ValueGenerated);
    }

    [Fact]
    public void EveryTimePropertyInTheModelReadsATimeBackAsUtc()
    {
        var times = RuntimeModel.GetEntityTypes()
            .SelectMany(entityType => entityType.GetProperties())
            .Where(property => property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
            .ToList();
        var fromSql = new DateTime(2026, 12, 4, 8, 30, 0, DateTimeKind.Unspecified);

        Assert.NotEmpty(times);
        Assert.All(times, property =>
        {
            var converter = property.GetTypeMapping().Converter;
            Assert.NotNull(converter);
            var read = (DateTime)converter.ConvertFromProvider(fromSql)!;
            Assert.Equal(DateTimeKind.Utc, read.Kind);
            Assert.Equal(fromSql.Ticks, read.Ticks);
        });
    }

    private static IModel ReadModel(Func<GroundWerkDbContext, IModel> read)
    {
        // UseSqlServer with no connection string: the model needs the provider, not a database.
        var options = new DbContextOptionsBuilder<GroundWerkDbContext>().UseSqlServer().Options;
        using var context = new GroundWerkDbContext(options);
        return read(context);
    }

    private static string ReadDatabaseFile(params string[] path) =>
        File.ReadAllText(Path.Combine([RepoRoot(), "src", "GroundWerk.Database", .. path]));

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "GroundWerk.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("No GroundWerk.slnx above the test's folder.");
    }

    [GeneratedRegex(@"START\s+WITH\s+(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex StartWith();

    [GeneratedRegex(@"INCREMENT\s+BY\s+(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex IncrementBy();

    [GeneratedRegex(@"CHECK\s*\(\s*\[?Status\]?\s+IN\s*\(([^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex StatusCheck();

    [GeneratedRegex("'([^']*)'")]
    private static partial Regex QuotedName();
}
