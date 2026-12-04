using GroundWerk.Application.Organizations;
using Microsoft.Extensions.DependencyInjection;

namespace GroundWerk.Application;

public static class ApplicationServiceCollectionExtensions
{
    /// <summary>Registers the handlers that the API and the jobs both call.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<CreateOrganizationHandler>();
        services.AddScoped<GetOrganizationHandler>();
        return services;
    }
}
