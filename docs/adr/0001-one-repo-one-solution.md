# 1. One repo and one solution for everything GroundWerk ships

Status: Accepted

## Context

The API, the jobs and the outbox relay share one database. Changing a table they share touches the SQL project, the EF Core mapping, the code that reads or writes it, and their tests.

## Decision

One repo holds every app the team ships, with the SQL project, the team's infrastructure code and its pipelines. The apps, the SQL project and their tests are one solution, GroundWerk.slnx, with infra/ and pipelines/ beside it in the repo. Code that only these apps share is a project reference, never a package. Only what many teams consume by version gets a repo of its own: the pipeline templates, the company-wide packages and, once there are any, the Terraform modules. Path filters keep each app building and deploying on its own.

## Alternatives considered

- A repo per deployable, with shared code published as packages. Changing a shared column then takes a coordinated PR in each repo, plus a package release, merged in the right order.
- One repo with a solution per app, which keeps each solution small, but a change to a shared project has to build in every solution that holds it, and no one solution opens the whole system.

## Consequences

- One PR changes a table, its mapping, the code that uses it and the tests together.
- Each pipeline needs path filters, or every change builds and deploys everything.
- The paths are a contract: path filters, GroundWerk.slnx, build.cs and AGENTS.md depend on them, so moving a project means changing all four in the same PR.
