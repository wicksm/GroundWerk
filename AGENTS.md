# AGENTS.md

How to work in GroundWerk, for people and coding agents. A PR that changes a convention changes this file too.

## Layout

- `GroundWerk.slnx` is the one solution. Add each new project to it with `dotnet sln GroundWerk.slnx add`.
- `build.cs`: the build script, which .NET 10 runs as a file-based app. Its Bullseye targets restore, build, test, pack and publish, so a pipeline's YAML only runs it ([ADR 0005](docs/adr/0005-one-build-script.md)). Its `#:package` lines carry no versions, since those live in Directory.Packages.props.
- `.devcontainer/`: the image that VS Code's dev container and the pipelines' container jobs run in, with every tool pinned and checked against its checksum, and the pre-commit hook that runs gitleaks ([ADR 0007](docs/adr/0007-one-dev-and-build-image.md)). A PR that moves Aspire.AppHost.Sdk in global.json moves ASPIRE_CLI_VERSION in its Dockerfile too.
- `.vscode/launch.json`: F5 starts the AppHost through VS Code's Aspire extension, with the debugger attached to api and jobs.
- `.claude/`: Claude Code's project skills, in `skills/`, and subagents, in `agents/`. The work-on-user-story skill and its subagent, story-coder, set the same model and effort in their frontmatter, so a PR that changes one changes both ([ADR 0011](docs/adr/0011-stories-go-to-prs-through-a-claude-code-skill.md)).
- `src/GroundWerk.Domain`: entities, value objects and the domain's rules, including the field enums that the database's overridable-field registry mirrors.
- `src/GroundWerk.Application`: the handlers that the API and the jobs both call, validation and the unit of work.
- `src/GroundWerk.Infrastructure`: the EF Core DbContext and its mappings, the interceptors and the outbox writer.
- `src/GroundWerk.Contracts`: the published event types and the AsyncAPI source. Other teams code against them, so they stay plain types.
- `src/GroundWerk.Database`: the SQL project, one file per object, built into a dacpac. It owns the schema: EF Core maps to it and never creates or changes it, so there are no migrations and no EnsureCreated.
- `src/GroundWerk.Host`: the one ASP.NET Core host, built into one image from one Dockerfile. Its Role setting, api or jobs, picks what a process runs ([ADR 0002](docs/adr/0002-one-host-two-roles.md)).
- `src/GroundWerk.AppHost`: the Aspire AppHost, which is how to run the solution locally. It starts SQL Server 2025, deploys the dacpac to its database, then starts the Host as api and as jobs. Phase 2 adds the Event Hubs emulator and Azurite to it. It's for local runs and tests only, since deploys are Helm and Terraform ([ADR 0003](docs/adr/0003-run-locally-with-the-apphost.md)).
- `src/GroundWerk.Workers.<Name>`: one project per worker. The kit's own worker, OutboxRelay, arrives with the outbox. Workers use Microsoft.Data.SqlClient and never reference Infrastructure or its DbContext.
- `tests/GroundWerk.UnitTests` and `tests/GroundWerk.IntegrationTests`, which calls the API through the Host against SQL Server in a container with the dacpac deployed ([ADR 0026](docs/adr/0026-integration-tests-run-sql-server-in-a-container.md)), with `tests/GroundWerk.ContractTests` when it arrives, and k6 scripts in `perf/`.
- `infra/azdo`: the Terraform that configures Azure DevOps, planned and applied by pipeline apply-azdo-terraform. The service's own Terraform and its Helm charts get folders of their own under `infra/`.
- infra/azdo's state lives in an Azure Storage blob that no Terraform root manages. Only the admin account runs `infra/bootstrap/state-storage.sh`, which made its account. To reach the state, run terraform init in `infra/azdo` only through `infra/azdo/init.sh`, with TF_VAR_workload set. `terraform fmt`, `terraform validate` and changes to the lock file need only `terraform init -backend=false`, which reaches no state ([ADR 0020](docs/adr/0020-terraform-state-in-azure-storage-and-a-pinned-apply.md)).
- Terraform's version and SHA-256 are pinned twice, in `.devcontainer/Dockerfile` and in `pipelines/templates/install-terraform.yml`. Change both in one PR, with the hash from that release's SHA256SUMS file once its signature checks out against HashiCorp's key ([ADR 0020](docs/adr/0020-terraform-state-in-azure-storage-and-a-pinned-apply.md)).
- apply-azdo-terraform runs terraform init with `-lockfile=readonly`, so a PR that adds or upgrades a provider also commits the `infra/azdo/.terraform.lock.hcl` that `terraform init -backend=false`, or `terraform init -backend=false -upgrade`, writes in the dev container ([ADR 0020](docs/adr/0020-terraform-state-in-azure-storage-and-a-pinned-apply.md)).
- `pipelines/`: one YAML file per pipeline, named after it, such as `apply-azdo-terraform.yml`, with steps that more than one pipeline uses in `pipelines/templates`.
- A pipeline that can reach a secret or a service connection keeps it behind an Only main check, since a push to any branch can start a pipeline with that branch's copy of its YAML ([ADR 0006](docs/adr/0006-ai-developer-signs-in-with-workload-identities.md)). The PR builds' two connections, registry-pull and sonarqube-cloud, are the first exception, since PR builds need them: they can do little beyond pulling the build image and sending SonarQube Cloud an analysis, and only pipelines build-groundwerk and build-innersource may use them ([ADR 0008](docs/adr/0008-pr-build-gates-on-sonarqube-and-gitleaks.md) and [ADR 0009](docs/adr/0009-innersource-packages-and-releases.md)). The second is feed-publisher, which pushes GroundWerk.InnerSource's releases: only a run of build-innersource that extends the ci template at a tag listed in infra/azdo/feed-publisher.tf may use it, from main or a v* tag, so a new tag of the template goes in that list before a repo that pushes moves to it, and settings.tf writes the list to Settings, for build-innersource to pass to the ci template from v3.1.0 on, so its builds fail early until a new tag is listed ([ADR 0015](docs/adr/0015-only-version-tags-push-to-the-feed.md)).
- Pipelines take this environment's names, such as the registry's, the pool's, build-groundwerk's SonarQube Cloud project key and Renovate's repos, from the private Settings repo that infra/azdo/settings.tf writes. Never write one into a file here, since these repos go public ([ADR 0012](docs/adr/0012-environment-names-come-from-settings.md)). No file names the Azure DevOps organization, or this environment's SonarQube Cloud organization. Pipelines take the organization's address from their run, as System.CollectionUri, the dev container takes it from AZDO_ORG on the dev VM, and SonarQube Cloud's names and the feed's address come from Settings ([ADR 0022](docs/adr/0022-the-azure-devops-organization-comes-from-where-each-tool-runs.md)).
- `tools/`: one folder per tool that a pipeline or a person runs and that isn't part of the product. `tools/ai-developer` is the AI developer, which pipeline run-ai-developer runs to take one user story or bug tagged ai-developer to one PR ([ADR 0006](docs/adr/0006-ai-developer-signs-in-with-workload-identities.md)). Check and test it with `npm run check` and `npm test` in that folder. `tools/renovate` is Renovate at a pinned version with its whole config, config.js, which pipeline run-renovate runs to open upgrade PRs ([ADR 0010](docs/adr/0010-renovate-and-minimum-versions.md)). Check config.js with `npm run check` in that folder. `tools/github-mirror` holds mirror.sh, which pipeline mirror-to-github runs to copy main and the tags of each repo but Settings, with their whole history, to its mirror on GitHub, with the old names renamed and every address rewritten to the account's no-reply address ([ADR 0013](docs/adr/0013-main-and-tags-are-mirrored-to-github.md)). `tools/auto-complete` holds set-auto-complete.ts, which a person runs to set a PR's auto-complete ([ADR 0023](docs/adr/0023-a-person-sets-auto-complete-with-one-command.md)). Check and test it with `npm run check` and `npm test` in that folder.
- `docs/adr`: one numbered file per design decision. A new ADR takes the next free number in docs/adr on main when its PR opens. A new ADR adds its row to docs/adr/README.md. When it changes an earlier ADR, it says so in its Context, adds itself to that ADR's Status line and ends each changed bullet with a note, as docs/adr/README.md describes. Once an ADR is on main, its decision changes only through a new ADR that amends or supersedes it, never by editing its own words. A list in an ADR is a record as of its date, and the code holds the current one. A Markdown file mentions an ADR as a relative link written as ADR and its four-digit number, such as [ADR 0002](docs/adr/0002-one-host-two-roles.md), and a code comment names its path in docs/adr instead.
- A folder holds one kind of thing, so a new kind of file gets a folder of its own rather than joining one that holds something else. A Terraform root's .tf files stay together in one folder, since Terraform reads only the folder it runs in. Names say what a thing is for: a pipeline is named for what it acts on and what it does.

Project references point inward: Host references Infrastructure, Infrastructure references Application, and Application references Domain and Contracts. Domain and Contracts reference nothing. The AppHost references the projects it starts, and nothing references the AppHost.

## Build, test and run

- Work in the dev container: on the dev VM, clone the repo into a folder of its own, open it in VS Code and choose Reopen in Container. After a change to `.devcontainer/`, run Dev Containers: Rebuild Container.
- Work on GroundWerk.InnerSource and GroundWerk.PipelineTemplates in this dev container too. Clone each from Azure Repos into `/workspaces`, beside GroundWerk, and open it with File > Open Folder, so its builds and commits get the image's tools and pre-commit hook without a dev container of its own. `/workspaces` is the dev VM's folder that holds GroundWerk, so keep only these three repos in it: the dev container won't start while anything else is there ([ADR 0007](docs/adr/0007-one-dev-and-build-image.md)).
- GroundWerk.InnerSource's packages, such as GroundWerk.Telemetry, come from nuget.org, nuget.config's only source, like every other package, so a restore needs no sign-in ([ADR 0014](docs/adr/0014-releases-go-to-nuget-org-from-github.md)). Never add another source there, since a clone from GitHub couldn't restore from it. Only a version tag's build of GroundWerk.InnerSource pushes to the innersource feed, as feed-publisher, so no PR build has prereleases there, and its README.md says how to try a change before it's released ([ADR 0015](docs/adr/0015-only-version-tags-push-to-the-feed.md)).
- Build and test with `dotnet run build.cs`, the same command the pipelines run. It builds in Release, runs every test, packs, publishes the Host and the dacpac into artifacts/, and ends by printing the SDK, the version, the test count and the packages. It must pass with no warnings before a PR. `dotnet run build.cs -- test` stops after the tests, and `dotnet run build.cs -- --list-tree` shows every target and what it depends on. global.json pins the .NET 10 SDK and runs the tests on Microsoft Testing Platform, which is why `dotnet test` takes `--solution`.
- End every file you write with a newline, as .editorconfig asks. `dotnet run build.cs` checks every tracked text file for one first, and names any file without it.
- build.cs runs the tests with code coverage, which writes a Cobertura file to artifacts/test-results for SonarQube Cloud. Every test project references Microsoft.Testing.Extensions.CodeCoverage, since one without it fails on `--coverage`. Coverage counts only the assemblies a test loads, so give each project with code a test that uses it.
- Versions come from git tags through MinVer. A tag such as v1.2.0 makes its commit 1.2.0, and each later commit a pre-release of the next patch, such as 1.2.1-alpha.0.3 three commits on. MinVer needs the whole history and the tags, so build.cs stops in a shallow clone, and every pipeline that runs build.cs checks out with `fetchDepth: 0` and `fetchTags: true` ([ADR 0005](docs/adr/0005-one-build-script.md)).
- Run the solution locally with `dotnet run --project src/GroundWerk.AppHost`. It starts SQL Server and deploys the dacpac to its database before it starts the Host as api and as jobs, and prints a link to the Aspire dashboard, which shows each one's state, health and logs. Ctrl+C stops everything. To run one role on its own, use `dotnet run --project src/GroundWerk.Host`, adding `-- --Role=jobs` for the jobs.
- Coding agents and scripts use the Aspire CLI instead, since that command runs until Ctrl+C. The dev container has it at the version of Aspire.AppHost.Sdk in global.json, so run it as `aspire <command> --apphost src/GroundWerk.AppHost --non-interactive --nologo`, with the commands `start`, `wait <resource>`, `describe --format Json`, `logs <resource> --format Json`, `otel traces <resource> --format Json`, `otel logs <resource> --format Json` and `stop`. Outside the dev container, use `dotnet dnx --yes aspire.cli@<version> --` in place of `aspire`, with that version. Without `--format Json`, describe and logs print nothing when their output isn't a terminal. Never show the dashboard's login link or a resource's environment, since they hold the dashboard's token and keys, and never show the AppHost's own output, since it prints the login link.
- Never run `aspire publish` or `aspire deploy` ([ADR 0003](docs/adr/0003-run-locally-with-the-apphost.md)).
- Give every endpoint the AppHost makes a fixed port, as api has 5291 and jobs 5292, so each run uses the same ports and the dev container's Ports tab lists only those. SQL Server's is 14330, not 1433, so it can't clash with a SQL Server already installed.
- Pin every container image the AppHost runs to a specific tag, such as SQL Server's 2025-CU11-ubuntu-24.04, never a moving one such as 2025-latest. SQL Server's image and tag live only in Directory.Build.props, which the AppHost and the integration tests both read, so the tests run the AppHost's image and tag ([ADR 0026](docs/adr/0026-integration-tests-run-sql-server-in-a-container.md)).
- Anything that listens in the dev container binds to localhost, since the dev container shares the dev VM's network ([ADR 0007](docs/adr/0007-one-dev-and-build-image.md)).

## Code

- Directory.Build.props sets .NET 10, nullable reference types, implicit usings, the recommended analyzers and warnings as errors for every C# project, so project files don't repeat them. Fix a warning rather than suppress it, and never lower those settings.
- Package versions live only in Directory.Packages.props. Add a package with `dotnet add <project> package <name>`, which records its version there.
- Code that only this repo uses is a project reference, never a package.
- build.cs packs only the projects in its packageProjects list, which stays empty until a project ships as a package.
- File-scoped namespaces that match the folder.
- Log through `[LoggerMessage]` source-generated methods, since the analyzers fail the build on calls such as `LogInformation`.
- Logs carry IDs, never names or other free text.
- Remove unused using directives from the files you change, since the build doesn't flag them.
- The Host sets up OpenTelemetry with `builder.AddTelemetry()` from the GroundWerk.Telemetry package, so a `[LoggerMessage]` method's values become fields of its log record, and each role's traces, metrics and logs show on the AppHost's dashboard.
- Generic names only: no company, product or customer names in code, configuration, docs, commit messages or a PR's title and description, since main is mirrored to a public repo and a squash merge's message goes public with it. They name no app built on the kit outside its repos either.
- No secrets in the repo: no tokens, keys, passwords or connection strings that hold them. Configuration reads them from the environment or Key Vault. The dev container's pre-commit hook refuses a commit that holds one, so take the secret out rather than skip the hook with `--no-verify`.
- docs/credentials.md lists each stored credential and when it expires, and holds no secret value. Update a credential's row in the change that adds or renews it.
- EF Core maps the dacpac's schema and never creates or changes it: no migrations, no EnsureCreated ([ADR 0017](docs/adr/0017-the-dacpac-owns-the-schema.md)). Its mapping rules:
  - One IEntityTypeConfiguration per entity, in Infrastructure's Configurations folder. No EF Core attributes in the domain.
  - Explicit table, schema, column types and lengths, matching the dacpac.
  - PascalCase names, such as dbo.Organizations and dbo.OrganizationIds, and named constraints, such as PK_Organizations.
  - Enums stored as strings, with a check constraint in the table and a test that the enum's names match the constraint's list.
  - IDs from a sequence in the dacpac through HiLo. GroundWerkDbContext declares the sequence in OnModelCreating with the dacpac's START WITH and INCREMENT BY, so HiLo's block size is the increment.
  - A rowversion column, mapped with IsRowVersion, as the concurrency token.
  - Times in datetime2, set in UTC from TimeProvider. GroundWerkDbContext's ConfigureConventions reads every time back as UTC, and a test checks every time in the model.
  - A handler takes one repository per aggregate, its interface in Application and its class in Infrastructure, and saves through IUnitOfWork, which only saves ([ADR 0018](docs/adr/0018-how-a-handler-validates-saves-and-is-traced.md)).
- A handler checks a request's fields in Application, keyed by the JSON field's name, and the entity keeps its own invariants, each with a test at its boundary ([ADR 0018](docs/adr/0018-how-a-handler-validates-saves-and-is-traced.md)).
- Endpoints are minimal APIs: one static class per resource, in its folder in the Host, such as Organizations/OrganizationEndpoints.cs, whose Map method puts all of the resource's routes on one MapGroup and is called from Program.cs for the api role. Each route maps to a named method in that class ([ADR 0019](docs/adr/0019-endpoints-are-minimal-apis.md)).
- Endpoints return TypedResults with Results<...> types, take and return records kept in the Host, never an entity, and answer every error with problem details.
- Query values go in as SQL parameters, never into SQL text, since SQL spans carry a command's text.

## Tests

- Every behavior change comes with tests.
- Unit tests use xUnit v3. Test names say what they check, in PascalCase.
- Tests reach a container that Testcontainers starts at its `Hostname` and mapped port, never at localhost, since in the dev container and in a container job, Docker runs outside the tests' own container ([ADR 0007](docs/adr/0007-one-dev-and-build-image.md)).

## Branches, commits and PRs

- In Claude Code, take a user story or bug to a PR with `/work-on-user-story <ID>`, which follows these rules and codes through story-coder.
- Branch from main as `story/<ID>-<short-name>` or `bug/<ID>-<short-name>`, with the work item's ID. main refuses direct pushes.
- End each commit message on the branch with `#<ID>`.
- Title the PR `<Type> <ID>: <what it does>`, in sentence case, with no `#ID` and no period, such as `Story 61: Remove the pipeline's old file and moved blocks`, and link it to its work item.
- Complete it with a squash merge whose message is `Merged PR <N>: ` followed by the PR's title, such as `Merged PR 54: Story 61: Remove the pipeline's old file and moved blocks`, and delete the branch. The story skill sets that auto-complete when it opens a PR. On any other PR, Renovate's and the AI developer's included, a person sets it before approving, with `node tools/auto-complete/set-auto-complete.ts` and the PR's number ([ADR 0023](docs/adr/0023-a-person-sets-auto-complete-with-one-command.md)). Completing a PR doesn't close its work item.
- Once the PR is completed and its work item closed, run `git fetch --prune` and delete the local branch with `git branch -D`. Check that the PR shows as completed first, since after a squash merge git can't tell the branch was merged.
- A PR needs an approval from a member of Reviewers other than its author and its last pusher, and its comments resolved. A push to its branch takes back its approvals. Coding agents never approve or vote on a PR, bypass a policy or run a pipeline.
- Every PR into main runs pipeline build-groundwerk unless it changes only docs or Markdown files: gitleaks scans each of its commits for secrets, then build.cs runs inside SonarQube Cloud's analysis, and a secret, a failing test or a failed quality gate fails it and blocks the PR ([ADR 0008](docs/adr/0008-pr-build-gates-on-sonarqube-and-gitleaks.md)). The gate asks for 80% coverage of new code. The scanner turns warnings-as-errors off, so the PR build doesn't catch a compiler warning, and build.cs must pass before the PR. A draft PR gets no PR build until it's published.
- The AI developer creates branches and opens PRs as groundwerk-ai-developer, but it can't push to main or to a branch it didn't create, or complete a PR. Each of its PRs needs an approval from a member of Senior Reviewers as well as one from Reviewers. A person sets its auto-complete with that command and approves it, and Azure DevOps completes it as that person. Tag a user story or bug ai-developer to let it take that item, which must sit in its team's AI Developer sub-area, such as GroundWerk\Platform\AI Developer, or another area in infra/azdo/ai-developer.tf's list ([ADR 0025](docs/adr/0025-the-ai-developer-works-in-a-sub-area-of-each-teams-area.md)).
- Renovate opens upgrade PRs as groundwerk-renovate from branches that start with renovate/, each linked to Feature 21. A person sets each one's auto-complete with that command and approves it, and Azure DevOps completes it as that person. Don't push to its branches, since Renovate then stops updating them. From a minimum version's deadline in infra/azdo/minimum-versions.tf on, every build that uses an older version of that package fails until it reaches the minimum, usually through Renovate's PR ([ADR 0010](docs/adr/0010-renovate-and-minimum-versions.md)).
- The GitHub repos are read-only mirrors: change code only in Azure DevOps, since a commit made on GitHub stops pipeline mirror-to-github's pushes to that repo until it's removed there. Never change or remove one of the pipeline's PRIVATE_RENAMES, since that would change commits already on GitHub, which stops every later push ([ADR 0013](docs/adr/0013-main-and-tags-are-mirrored-to-github.md)).
- Main's whole history and its tags go public, with the old names renamed, and pipeline mirror-to-github pushes nothing while one of the words on its private list, such as the project's old name, which older work items use, is in a file, a path, a commit's message or names, or a tag. Main's history can't be changed, so never write one in a commit, a tag, or a PR's title or description, which its merge commit's message can take ([ADR 0013](docs/adr/0013-main-and-tags-are-mirrored-to-github.md)).

## Definitions of Ready and Done

The wiki page Definitions of Done and Ready holds these too, so change both together.

Definition of Ready
- A why, and acceptance criteria the product owner has signed off.
- Two or three days of work, or split.
- Dependencies and the test approach named.
- Not blocked on an open decision.
- How you'll see it working beyond its tests, such as a trace in a dashboard, a blocked PR or a resource in the portal.

Definition of Done
- A linked work item.
- Approved by someone other than the author.
- Tests for every behavior change, with a green build and the SonarQube gate.
- AGENTS.md updated when a convention changes.
- Each design decision recorded as an ADR in docs/adr, naming the alternative it was chosen over, including each one a PR's description lists, since the squash merge keeps only the PR's title, through the message the story skill or the command sets. A convention goes in AGENTS.md, and a workaround in a comment where it's made.
- Telemetry and log fields on new paths.
- Deployed to ci, from phase 3.
- The story's state updated.

## Board states

- **New:** not started.
- **Active:** work has started. A story goes Active when its branch is made, and into the current sprint then, if it has none.
- **Closed:** the change is live and checked: after the apply for infrastructure, and after the deploy to ci for code from phase 3. Completing a PR doesn't close its story.
- **Removed:** dropped. Work items are never deleted.
- A Feature or Epic goes Active when its first child does, and Active again from Closed when a new child starts. It goes Closed when its description is met, not only when its current children are Closed.
