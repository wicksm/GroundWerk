# GroundWerk

GroundWerk is a starter kit for teams that build .NET 10 services on Azure with Azure DevOps. Its AI developer takes stories from the board to pull requests, and a person approves every merge and infrastructure change. The guardrails around the AI developer apply to every change, whoever makes it, so a team that doesn't want one can still use any of them.

## How a change reaches main

```mermaid
flowchart LR
    story["Story on the board"] --> ai["AI developer<br>pipeline run-ai-developer"]
    story --> person["A person with<br>Claude Code"]
    ai --> pr["Pull request"]
    person --> pr
    renovate["Renovate<br>pipeline run-renovate"] --> pr
    pr --> build["PR build<br>tests, gitleaks,<br>SonarQube Cloud"]
    build -->|"a person approves"| main["main"]
    main --> terraform["apply-azdo-terraform<br>applies infra/azdo<br>once approved"]
    main --> mirror["mirror-to-github<br>read-only copy<br>on GitHub"]
```

## What's in it

Each part has an ADR in [docs/adr](docs/adr/README.md), which records the decision and the alternative it was chosen over.

- **Gated pull requests.** Every change is a PR, and a person approves every merge. In this repo, unless a PR changes only Markdown files or the docs folder, its build runs the tests, scans the commits for secrets with gitleaks and has to pass SonarQube Cloud's quality gate ([ADR 0008](docs/adr/0008-pr-build-gates-on-sonarqube-and-gitleaks.md)).
- **One build everywhere.** `dotnet run build.cs` builds and tests the same way on every machine and in the pipelines ([ADR 0005](docs/adr/0005-one-build-script.md)), in one image for the dev container and the build ([ADR 0007](docs/adr/0007-one-dev-and-build-image.md)).
- **Azure DevOps as code.** The Terraform in infra/azdo sets up Azure DevOps itself, from the repos' branch policies to the pipelines and their permissions, and environment names come from a private Settings repo ([ADR 0012](docs/adr/0012-environment-names-come-from-settings.md)). Each apply waits for a Reviewer's approval, and the one identity that applies it has each of its grants listed with what it's for ([ADR 0016](docs/adr/0016-one-identity-applies-terraform-and-a-reviewer-approves.md)).
- **Dependencies kept current.** Renovate opens the PRs that keep packages and pipeline templates up to date, as its own identity, and builds hold to minimum versions ([ADR 0010](docs/adr/0010-renovate-and-minimum-versions.md)).
- **Shared code by version.** The pipeline templates and the shared packages each have a repo of their own, GroundWerk.PipelineTemplates and GroundWerk.InnerSource, and release by tag, while code that only this solution uses stays a project in it ([ADR 0001](docs/adr/0001-one-repo-one-solution.md) and [ADR 0009](docs/adr/0009-innersource-packages-and-releases.md)). The packages also go to nuget.org from GitHub through Trusted Publishing, so no key is stored ([ADR 0014](docs/adr/0014-releases-go-to-nuget-org-from-github.md)). In Azure DevOps, only a version tag's build pushes them to their feed, as an identity of its own, so no PR's code can ([ADR 0015](docs/adr/0015-only-version-tags-push-to-the-feed.md)).
- **A sample app to build on.** One host runs as the API, or as the jobs when started with `--Role=jobs`, and Domain, Application, Infrastructure, Contracts and Database projects are ready for a service's code ([ADR 0002](docs/adr/0002-one-host-two-roles.md)). An Aspire AppHost runs it locally ([ADR 0003](docs/adr/0003-run-locally-with-the-apphost.md)). The dacpac owns the schema, which EF Core maps without migrations ([ADR 0017](docs/adr/0017-the-dacpac-owns-the-schema.md)), and each handler checks its input, saves through a repository and a unit of work, and is traced down to its SQL ([ADR 0018](docs/adr/0018-how-a-handler-validates-saves-and-is-traced.md)). When the first encrypted column arrives, its tests make their own Always Encrypted keys, so a PR build needs no Key Vault ([ADR 0004](docs/adr/0004-tests-make-their-own-always-encrypted-keys.md)).
- **The AI developer.** It's a Claude Agent SDK program that pipeline run-ai-developer runs as its own identity. It signs in with workload identity federation instead of stored keys, can push only its own branches, and its PRs go through the same gates and approval as anyone's ([ADR 0006](docs/adr/0006-ai-developer-signs-in-with-workload-identities.md)). People can take stories to PRs too, through a Claude Code skill ([ADR 0011](docs/adr/0011-stories-go-to-prs-through-a-claude-code-skill.md)).

## How this project is run

GroundWerk is a solo project, run in two-week sprints with AI agents doing part of the development: the AI developer and the Claude Code skill described above. One person is its product owner and tech lead, and plans the work as epics, features and stories on Azure Boards.

- **Sizing.** Stories are pointed 1, 2, 3 or 5 by size relative to stories already done, and anything over two or three days of work is split. Points stay on that scale whoever does the work, so the AI agents' gain is judged by cycle time and throughput, not velocity.
- **Done.** A story is done when its PR, linked to it, has a person's approval, tests for each behavior change with a green build and SonarQube's quality gate, and an ADR for each design decision. The story closes once its change is in place and checked, not when its PR merges. [AGENTS.md](AGENTS.md#definitions-of-ready-and-done) has the full Definitions of Ready and Done.
- **Metrics.** Story cycle time, from a story going Active to Closed, and throughput, the stories and bugs closed each sprint, are measured today, on the project's dashboard in Azure DevOps. PR cycle time, review cycles and DORA's software delivery metrics are defined but not measured yet, and the DORA metrics need deploys to production, which GroundWerk doesn't have yet.

## Quickstart

You need Docker and VS Code with the Dev Containers extension, on an x64 machine, since the image is built for x64 only. The dev container has the .NET SDK and every tool this repo uses.

1. Clone the repo into a folder of its own, inside WSL if you're on Windows. The dev container mounts ~/.azure and ~/.ssh/known_hosts, for the Azure CLI and SSH, and Docker won't start it if either is missing, so create them if you need to: `mkdir -p ~/.azure ~/.ssh && touch ~/.ssh/known_hosts`. The dev container also reads AZDO_ORG, your Azure DevOps organization's name, from your machine, or from WSL if you're on Windows, for the Azure DevOps MCP server and Terraform run by hand, so export it at the top of its ~/.bashrc, before its check for an interactive shell: `export AZDO_ORG=<your-organization>`.
2. Open the repo in VS Code and choose **Reopen in Container**.
3. In the dev container's terminal, build and test with `dotnet run build.cs`, the same command the pipelines run, which puts its output in artifacts/. Every package comes from nuget.org, so the restore needs no sign-in.
4. Run it with `dotnet run --project src/GroundWerk.AppHost`, which starts the Host as the API and as the jobs and prints a link to the Aspire dashboard, with their traces, metrics and logs. In VS Code, F5 does the same with the debugger attached.

That runs GroundWerk on your machine. Setting it up in your own Azure DevOps organization, with its Settings repo, identities and infra/bootstrap, isn't written down yet.

## The private Settings repo

The pipelines need a few of this environment's names, such as the container registry's, the agent pool's and build-groundwerk's SonarQube Cloud project key. They're in Settings, a private repo in the same Azure DevOps project, and the mirror to GitHub skips it. So the public files don't tell anyone which registry or SonarQube Cloud project to look for, and a copy of the kit in another organization gets its own Settings from its own infra/azdo ([ADR 0012](docs/adr/0012-environment-names-come-from-settings.md)). No file names the Azure DevOps organization either. Pipelines take it from their run and the dev container from one variable on your machine, so a copy in another organization sets its own values and changes no file ([ADR 0022](docs/adr/0022-the-azure-devops-organization-comes-from-where-each-tool-runs.md)).

- **Names, not secrets.** Its variables.yml holds names and one group's ID, and no secrets. They still matter: they pick the pool a job runs on, the registry its image comes from and the group whose approval an AI developer PR needs. The names show in the pipelines' runs and logs, which only the project's members can read.
- **Terraform writes it.** infra/azdo/settings.tf writes variables.yml, and its next apply puts back any other change. Contributors can read Settings but can't push to it. Its main still has a reviewer policy, since an Only main check on the pipelines' service connections needs a branch policy on every repo a run reads, and Terraform's identity may push past it.
- **The pipelines read it as YAML.** A pipeline needs some of these names when it compiles, for a container job's image and a job's pool. Template expressions fill those in, and they see only variables defined in YAML, not those in a variable group or set in the UI. So a pipeline that needs a name adds Settings as a repository resource and its file as a variables template, and reads the name with a template expression, as here for a job's pool:

```yaml
resources:
  repositories:
    - repository: settings
      type: git
      name: Settings

variables:
  - template: variables.yml@settings

jobs:
  - job: build
    # Set on the job, since a pipeline's root pool can't hold a template expression
    pool:
      name: ${{ variables.pool }}
```

Each such pipeline also needs an entry in settings.tf's pipeline authorizations, or its first run waits for someone to permit it.

This is variables.yml, with placeholders in place of this environment's values:

```yaml
# Written by infra/azdo/settings.tf, whose next apply puts back any other change. main has a
# branch policy, which Terraform's identity may push past.
variables:
  # The container registry's login server, from infra/azdo/registry.tf
  - name: registry
    value: <registry>.azurecr.io
  # The Managed DevOps Pool's name, from infra/azdo/pool.tf
  - name: pool
    value: <pool>
  # The key of the SonarQube Cloud project that pipeline build-groundwerk analyzes
  - name: sonarProjectKey
    value: <sonar-project-key>
  # The repos Renovate opens upgrade PRs in
  - name: renovateRepositories
    value: '["<project>/<repo1>","<project>/<repo2>"]'
  # The group whose approval each AI developer PR needs, from infra/azdo/ai-developer.tf
  - name: seniorReviewersId
    value: <group-id>
```

## Contributing

The repos live in Azure DevOps, and this copy on GitHub is a read-only mirror of main and the tags ([ADR 0013](docs/adr/0013-main-and-tags-are-mirrored-to-github.md)), so a pull request opened on GitHub isn't merged. AGENTS.md has the layout, the conventions, how branches, commits and PRs are named, and the Definitions of Done and Ready.

## License

MIT, as LICENSE says.
