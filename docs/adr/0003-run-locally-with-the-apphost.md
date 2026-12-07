# 3. Run the solution locally with an Aspire AppHost

Status: Accepted

Not built yet: the Helm charts for deploys, and a cache for the Aspire CLI bundle in CI.

## Context

The Host runs as two processes, the API and the jobs ([ADR 0002](0002-one-host-two-roles.md)). The Host needs SQL Server 2025, with the dacpac deployed to its database, and phase 2 adds the Event Hubs emulator and Azurite, which local runs and integration tests need too. Starting each one by hand, with its own port, Role and settings, is slow and differs from one machine to the next.

## Decision

src/GroundWerk.AppHost is an Aspire AppHost, and `dotnet run --project src/GroundWerk.AppHost` is how to run the solution locally. It starts SQL Server 2025 in a container and deploys the dacpac to its database ([ADR 0017](0017-the-dacpac-owns-the-schema.md)), then starts the Host twice, as api and as jobs, each with a health check on /health and the database's connection string, and the Aspire dashboard shows their state, health and logs. SQL Server gets no data volume and Aspire's default session lifetime, so each run starts a fresh container, and Aspire makes its password, so there's no secret to set up. Phase 2 adds its other dependencies to the same AppHost. The AppHost is for local runs and tests only: deploys stay Helm and Terraform, so the repo never uses `aspire publish` or `aspire deploy`. global.json pins the Aspire SDK's version.

## Alternatives considered

- Docker Compose for the dependencies, with the Host started by hand in each role, which leaves ports, Role values and settings to each developer and has no dashboard for logs and health.
- Aspire's publish and deploy, which would make the AppHost a second description of production beside the Helm charts and Terraform.
- A data volume and a persistent lifetime, which keep local data and the container between runs, but need the same password on every run, so a secret kept on each machine, and leave SQL Server running after the AppHost stops.

## Consequences

- One command starts everything with the right Role and settings, and the dashboard shows whether each part is healthy.
- Each run starts with an empty database: the dacpac's deploy makes the schema again, and local data is entered again. So no local run deploys over an existing schema, as each environment's deploys will.
- The first build downloads the Aspire CLI bundle, about 150 MB, into the NuGet cache, so the dev container and CI should cache it.
- The dashboard serves plain http on localhost, so it's opened on the dev machine or through an SSH tunnel. Its login link holds a token, so it isn't shared.
