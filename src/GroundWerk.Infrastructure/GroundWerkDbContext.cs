using GroundWerk.Application;
using GroundWerk.Infrastructure.Configurations;
using GroundWerk.Infrastructure.Conversions;
using Microsoft.EntityFrameworkCore;

namespace GroundWerk.Infrastructure;

/// <summary>
/// Maps the dacpac's schema and saves as the unit of work. The dacpac creates and changes the
/// schema, so this context never does: no migrations and no EnsureCreated (docs/adr/0017).
/// </summary>
public sealed class GroundWerkDbContext(DbContextOptions<GroundWerkDbContext> options) : DbContext(options), IUnitOfWork
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // One UTC rule for every time (AGENTS.md). Properties<DateTime>() covers DateTime? too.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        // Each sequence as the dacpac declares it, so HiLo's block size is its INCREMENT BY.
        modelBuilder.HasSequence<long>(OrganizationConfiguration.IdSequence, OrganizationConfiguration.Schema)
            .StartsAt(1)
            .IncrementsBy(10);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GroundWerkDbContext).Assembly);
    }
}
