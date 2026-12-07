# 15. Only a version tag's build pushes to the feed, as its own identity

Status: Accepted

## Context

[ADR 0009](0009-innersource-packages-and-releases.md) had every PR build of GroundWerk.InnerSource push prereleases to the innersource feed, signed in as the project's build service, which held the feed's Feed Publisher role. [ADR 0014](0014-releases-go-to-nuget-org-from-github.md) moved that sign-in into a push job that runs none of the repo's code, but every job still ran as the build service, so a PR that changed its pipeline's YAML, or a PR's code that reached its job's own token, could still push to the feed. Since [ADR 0014](0014-releases-go-to-nuget-org-from-github.md), every restore comes from nuget.org, so no build needs a PR's prereleases. An Azure DevOps service connection can sign in through workload identity federation, so an identity can push with no stored secret, and checks on the connection decide which runs may use it. This ADR amends [ADR 0009](0009-innersource-packages-and-releases.md) and [ADR 0014](0014-releases-go-to-nuget-org-from-github.md).

## Decision

```mermaid
flowchart LR
    pr["PR build or<br>build of main"] -->|"no push job"| nopush["Nothing reaches<br>the feed"]
    tag["Version tag on<br>GroundWerk.InnerSource's<br>main"] --> build["build job:<br>checks the tag is on main<br>and runs build.cs"]
    build -->|"packages"| push["push job:<br>runs no repo code and<br>signs in as feed-publisher"]
    checks["feed-publisher's checks:<br>the ci template at a listed tag,<br>from main or a v* tag"] -.->|"let it"| push
    push --> feed["innersource feed,<br>where the build service<br>is a Reader"]
```

- Identity groundwerk-feed-publisher pushes the packages to the feed. Terraform makes its app registration and service principal, which groundwerk-azdo owns, and gives it a Stakeholder seat, which includes Azure Artifacts at no cost. Its group, Feed Publishers, holds the feed's Feed Publisher role and is a member of Readers.
- It signs in only through service connection feed-publisher, of the Azure DevOps type, with workload identity federation, so it holds no secret. The connection and its federated credential are made by hand, since the azuredevops provider can't make that type (infra/azdo/feed-publisher.tf).
- Only build-innersource may use the connection, and two checks guard it. A Required template check lets only a run that extends stages/ci.yml in GroundWerk.PipelineTemplates, at a tag that infra/azdo/feed-publisher.tf lists, use it. A Branch control check refuses a run from a PR or any branch but main. It allows main because it checks every repo a run reads, and a tag's run reads the Settings repo at main, and it doesn't verify branch protection, since a tag has no branch policies.
- The ci template, from v3.0.0, pushes only in a v* tag's build, from its push job, after the build job has checked that the tag is on main. A repo that names packageFeed names feedConnection too. The push job signs in through AzureCLI@3, as run-renovate does, and hands the connection's one-hour token to NuGet for the push command only.
- The project's build service is a Reader on the feed, so no job's own token can push, and PR builds and builds of main push nothing.

## Alternatives considered

- Keeping PR prereleases, pushed by the new identity. A PR's YAML runs in its own build, so the connection would be open to unreviewed code again.
- NuGetAuthenticate's input for an Azure DevOps service connection. Microsoft's task reference says it needs feedUrl, and the task's source refuses a feedUrl in the same organization, so it can't be relied on for this organization's own feed.
- A Reviewer's approval of each push. It would add a person to every release that the checks and the template's tag-on-main check already guard, and it stays the fallback if Branch control stops taking a tag.
- A Basic seat, which costs a license once the organization's five free ones are used, and brings Repos and Boards, which the identity doesn't need.
- Retiring the feed, since nothing restores from it now. It stays as the private feed that [ADR 0014](0014-releases-go-to-nuget-org-from-github.md) says a company whose packages stay private would restore from.

## Consequences

- A PR, its YAML and its code can't push to the feed: the build service is a Reader, and the connection refuses a PR's run. This closes the risk that [ADR 0014](0014-releases-go-to-nuget-org-from-github.md)'s Consequences left for the feed.
- Terraform's own identity, groundwerk-azdo, is a Project Collection Administrator, which Azure DevOps makes an owner of every feed, so apply-azdo-terraform could still push. That identity's reach is a decision of its own.
- A new tag of the ci template has to be in feed-publisher.tf's list before a repo that pushes moves its pin to it, or that repo's next release fails the connection's check until Terraform adds the tag. infra/azdo/settings.tf writes the list to Settings, for build-innersource to pass to the ci template from v3.1.0 on, so the PR that moves the pin fails its own build until the tag is listed, rather than the release.
- Trying a change before it's released means building it with build.cs and restoring it from artifacts/packages, since no PR build pushes prereleases now. The PR prereleases already in the feed stay, as nothing deletes them.
- A release still reaches nuget.org only through the mirror and GitHub's workflow, which this decision doesn't change.
