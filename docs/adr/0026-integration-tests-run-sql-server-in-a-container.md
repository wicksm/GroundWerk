# 26. The integration tests run SQL Server in a container, with the dacpac deployed

Status: Accepted

## Context

The sample's unit tests fake the database, with a fake repository and unit of work, so nothing proves its SQL, its mapping or the dacpac's schema work together until someone runs the AppHost. The dacpac owns the schema ([ADR 0017](0017-the-dacpac-owns-the-schema.md)), and the app runs on SQL Server, so a test of its SQL needs SQL Server with the dacpac deployed. Every PR into main runs build-groundwerk, which runs build.cs in a container job in the dev image, on a Microsoft-hosted ubuntu-24.04 agent, with the agent's Docker socket mapped into the job ([ADR 0008](0008-pr-build-gates-on-sonarqube-and-gitleaks.md)).

This ADR builds what [ADR 0007](0007-one-dev-and-build-image.md)'s line 5, under its Status line, left: "Not built yet: Testcontainers, which a later story's container tests bring."

## Decision

- tests/GroundWerk.IntegrationTests is a test project in the solution, so `dotnet run build.cs` runs it with the unit tests, with coverage, in the dev container and in every PR build.
- An xUnit v3 assembly fixture, SqlServerFixture, starts one SQL Server container for the whole run with Testcontainers, before the first test, and disposes it at the run's end, which removes it. Testcontainers' Ryuk container removes it if the run dies first. Its password is made for each run, so no secret is written down.
- The container runs the image and tag the AppHost runs. Directory.Build.props is the one place they're written, as SqlServerImage and SqlServerImageTag. The AppHost reads only the tag and keeps Aspire.Hosting.SqlServer's own registry and image, and the tests read both.
- The fixture deploys the dacpac that the solution builds into a database named groundwerk with DacFx, before the first test, allowing the other platform, as the AppHost does, since the dacpac targets Azure SQL Database. A fresh clone needs no tool, server or sign-in beyond Docker.
- The tests reach the container at Testcontainers' Hostname and mapped port, which its connection string carries, never at localhost, since Docker runs outside the tests' own container ([ADR 0007](0007-one-dev-and-build-image.md)).
- Each test starts a Host of its own, in the tests' own process, in the api role, through WebApplicationFactory, with its groundwerk connection string pointing at that database and a fake clock of its own as its TimeProvider.
- The database is shared by every test in the run, so each test makes its own organizations, with names no other has, and checks only those. The tests pass in any order, on a database other tests have used.

## Alternatives considered

- EF Core's in-memory provider, or SQLite. Neither is SQL Server, and neither can take the dacpac, so the sequence, the constraints and the column types would go untested.
- A shared test database, whose data outlives each run, and which needs a server that's always up and a secret to reach it.
- Aspire's test host, which starts the whole AppHost, with both roles. It's kept for end-to-end tests, and is more than a test of the API's SQL needs.
- The tag written as a constant in the tests and checked against the AppHost's by a test, which writes the tag twice.
- One Host shared by every test, which would start faster, but whose tests would share one clock, so a test couldn't set its own times.

## What it costs

The container and the dacpac's deploy add time to every PR build, which runs on Microsoft-hosted agents with 1,800 free minutes a month.

- This ADR's PR build, run 347, took 4m19s. build-groundwerk's last five successful PR builds before it (runs 343, 338, 332, 330 and 329) averaged 3m43s, so the container and the dacpac's deploy add about 36 seconds a run.
- build-groundwerk ran 81 times in the 30 days to that build, PR builds and builds of main together. Each one runs build.cs, so the tests add about 49 minutes a month, about 3% of the 1,800 free minutes. Those 81 runs took about 271 minutes, so build-groundwerk would use about 320 minutes a month, about 18% of the free minutes, before counting the other pipelines on hosted agents.

If the minutes run short, the fallback is to run build-groundwerk on the project's Managed DevOps Pool (infra/azdo/pool.tf), which is billed in Azure rather than taken from the free minutes.

## Consequences

- A PR that breaks the API's SQL, its mapping or the dacpac fails its build before it merges, rather than when someone runs the AppHost.
- Running `dotnet run build.cs` needs Docker, in the dev container and in a pipeline, and the first run on a machine pulls SQL Server's image.
- A move to a new SQL Server tag is one change in Directory.Build.props, which the AppHost and the tests both take.
- Rows that earlier tests in a run saved stay in its database until the container is removed, so no test assumes the database is empty.
- A test that wrongly reached the container at localhost would pass in the dev container, which shares the dev VM's network, and fail only in the PR build.
- SQL Server's image is about 2.2 GB unpacked, and run 347 warned that the Microsoft-hosted agent's disk was over 96% full, so a further container may need disk space freed first or the Managed DevOps Pool.
