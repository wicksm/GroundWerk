# 19. Endpoints are minimal APIs, one class per resource

Status: Accepted

## Context

The api role serves the HTTP endpoints ([ADR 0002](0002-one-host-two-roles.md)), and each endpoint binds a request, calls a handler in Application and turns its result into a response ([ADR 0018](0018-how-a-handler-validates-saves-and-is-traced.md)). ASP.NET Core can write them as minimal APIs, which map a route to a method, or as MVC controllers, classes whose actions are routed by attributes. [Microsoft's guidance](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/apis) recommends minimal APIs for new projects, and since the .NET 8 SDK [the web API template](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-new-sdk-templates) uses them unless asked for controllers. Organizations are the first resource, and the ones after them will copy its layout, so a route has to stay easy to find when there are hundreds.

## Decision

- Endpoints are minimal APIs.
- Each resource has one static class in its folder in the Host, beside its request and response records, such as Organizations/OrganizationEndpoints.cs. Its one Map method, such as MapOrganizationEndpoints, maps all of the resource's routes, and Program.cs calls it for the api role. So Program.cs lists the resources, and each resource's routes are in one file, as a controller's actions are.
- A resource's routes share one route group, made by MapGroup with the resource's prefix, such as /organizations. The prefix is written once, and what the routes share, such as authorization or OpenAPI tags, is set once on the group.
- Each route maps to a named method in the class, such as CreateAsync, not a lambda, so a search or a stack trace finds it by name.
- The Host's own routes, /health and /version, stay in Program.cs, where both roles map them.

## Alternatives considered

- MVC controllers, one per resource, which many .NET developers know and which give each resource a class. They offer more out of the box, such as extensible model binding, advanced validation, application parts and OData, but this API needs none of it: handlers validate in Application ([ADR 0018](0018-how-a-handler-validates-saves-and-is-traced.md)), and a static class per resource already gives each resource its own file.
- Every route mapped in Program.cs, as the template's sample route is, which is the quickest start but leaves one file that grows with every route.
- One class per endpoint, the pattern libraries such as FastEndpoints are built on, which keeps each endpoint small but spreads a resource over many files and adds a dependency.

## Consequences

- A resource's routes are in its folder, and Program.cs's Map calls list what the api role serves.
- A new resource adds its class and one Map call in Program.cs's api block. A route mapped anywhere else breaks the layout.
- What a controller takes from attributes, such as authorization, goes on the route group, or on one route when only it needs it.
- A resource that needs what only controllers offer out of the box, such as OData, gets a new ADR, since one app can serve controllers beside minimal APIs.
