# 18. How a handler validates, saves and is traced

Status: Accepted

## Context

Saving an organization is the first write path, from an endpoint through a handler in Application to SQL, and the paths after it will copy it. The api and jobs roles call the same handlers ([ADR 0002](0002-one-host-two-roles.md)), so a handler can't rely on anything an endpoint does for it. Each path needs to check its input, save its changes together, and show in a trace from the request to its SQL commands.

## Decision

- A handler takes one repository per aggregate, such as IOrganizationRepository, and saves through IUnitOfWork, which only saves. Each repository's interface is in Application and its class in Infrastructure, and GroundWerkDbContext is the unit of work. Both are scoped, so a request's repositories and its unit of work share one DbContext.
- A handler checks a request's fields in Application, keyed by the JSON field's name, such as name, so the Host turns the errors straight into a 400 with problem details. The entity keeps the same rule as its own invariant, so no path, the jobs' included, can make an organization with a bad name.
- The Host traces SQL commands with OpenTelemetry.Instrumentation.SqlClient, so a request's trace carries on into each SQL command it runs. Story 94 moves this into GroundWerk.Telemetry, beside the rest of the telemetry setup.
- Connections aren't retried yet. When phase 3 moves to Azure SQL Database, EnableRetryOnFailure comes with a rule: a transaction that a handler starts runs inside EF Core's execution strategy, so a retry repeats the whole transaction.
- The response leaves out the row version until updates arrive, when it comes back as an ETag.

## Alternatives considered

- Handlers that use the DbContext directly, which ties Application to EF Core and makes each handler's test need a database or EF Core's in-memory provider. Or a unit of work that holds every repository, which every handler's test has to fake whole, and which grows with every aggregate.
- .NET 10's built-in validation of minimal API parameters, through attributes such as StringLength. The name's rule trims first, which the length attributes don't, and the jobs role calls handlers with no endpoint in front of them, so the rule has to live in Application either way.
- Aspire's EF Core integration, Aspire.Microsoft.EntityFrameworkCore.SqlServer, which traces SQL too, but also adds a health check on the database and turns on retries, neither of which is wanted yet. A database health check would also stop a role answering /health whenever SQL is down.
- Retries on now, which give nothing against a local SQL Server, and which make any transaction a handler starts fail until the execution strategy rule above is in place.
- The row version in the response now, as a field that no request can use until updates arrive.

## Consequences

- Each new aggregate adds a repository interface, a class and a fake for tests, and a handler's constructor names exactly the repositories it uses.
- A name's rule is written twice, in the handler's check and in the entity, with a test at each boundary.
- Until story 94, the Host adds SQL tracing on top of GroundWerk.Telemetry's setup, so another app using the package doesn't get it.
- A transient SQL error fails the request until phase 3 turns retries on.
