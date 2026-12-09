using GroundWerk.Application.Organizations;
using Microsoft.AspNetCore.Http.HttpResults;

namespace GroundWerk.Host.Organizations;

public static class OrganizationEndpoints
{
    /// <summary>Maps POST /organizations and GET /organizations/{id}, which only the api role serves.</summary>
    public static IEndpointRouteBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/organizations");
        group.MapPost("", CreateAsync);
        group.MapGet("/{id:long}", GetAsync);
        return endpoints;
    }

    private static async Task<Results<Created<OrganizationResponse>, ValidationProblem>> CreateAsync(
        CreateOrganizationRequest? request,
        CreateOrganizationHandler handler,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request?.Name, cancellationToken);
        if (result.Organization is not { } organization)
        {
            return TypedResults.ValidationProblem(result.Errors);
        }

        var logger = loggerFactory.CreateLogger(typeof(OrganizationEndpoints));
        OrganizationLog.Created(logger, organization.Id);
        return TypedResults.Created($"/organizations/{organization.Id}", OrganizationResponse.From(organization));
    }

    private static async Task<Results<Ok<OrganizationResponse>, NotFound>> GetAsync(
        long id,
        GetOrganizationHandler handler,
        CancellationToken cancellationToken)
    {
        var organization = await handler.HandleAsync(id, cancellationToken);
        return organization is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(OrganizationResponse.From(organization));
    }
}
