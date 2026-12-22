using GroundWerk.Application;
using GroundWerk.Application.Organizations;
using GroundWerk.Infrastructure.Organizations;
using GroundWerk.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GroundWerk.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DbContext as the unit of work, and each repository and the outbox, scoped, so a
    /// request's repositories, its outbox and its unit of work share one DbContext. The connection
    /// string is only needed once a handler resolves them, so a process that never touches SQL starts
    /// without one.
    /// </summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, string? connectionString)
    {
        services.AddDbContext<GroundWerkDbContext>(options => options.UseSqlServer(
            connectionString ?? throw new InvalidOperationException("ConnectionStrings:groundwerk is missing, so the database can't be reached.")));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<GroundWerkDbContext>());
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IOutbox, OutboxWriter>();
        return services;
    }
}
