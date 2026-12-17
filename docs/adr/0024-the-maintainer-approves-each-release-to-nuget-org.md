# 24. The maintainer approves each release to nuget.org

Status: Accepted

## Context

In December 2026, HashiCorp reported unauthorized access to its CI systems, and then to HCP Terraform, which it suspended ([HCSEC-2026-64](https://discuss.hashicorp.com/t/hcsec-2026-64-security-update-regarding-hashicorp-ci-systems-updated-december-9-2026/78844)). It says it verified that its releases and providers are authentic, and asks users to pin providers with lock files, download only through official channels and avoid automated upgrades. Checking GroundWerk against that showed three gaps. [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md) closed the two in apply-azdo-terraform, Terraform's download and the providers its init installs.

The third is on GitHub. The mirror pushes each version tag to GroundWerk.InnerSource's copy on GitHub through a deploy key ([ADR 0013](0013-main-and-tags-are-mirrored-to-github.md)), and the tag's publish-to-nuget-org run published with no person involved ([ADR 0014](0014-releases-go-to-nuget-org-from-github.md)). Whoever held that key could push a version tag on a commit of their own, whose copy of the workflow skips the check that the tag is on main, and its run would publish to nuget.org.

This ADR amends [ADR 0014](0014-releases-go-to-nuget-org-from-github.md).

## Decision

```mermaid
flowchart LR
    subgraph release["publish-to-nuget-org, on GitHub"]
        tag["Version tag from the mirror"] --> build["Build job"]
        build --> wait["Publish job waits in nuget-org"]
        wait -->|"the maintainer approves"| nugetorg["nuget.org"]
    end
```

- Environment nuget-org on GitHub has the maintainer as its required reviewer, so each publish-to-nuget-org run's publish job waits until the maintainer approves it, and a version tag reaches nuget.org only when a person says so. The environment still takes only v* tags. With one maintainer, Prevent self-review is off, so the maintainer can approve a run they started.

## Alternatives considered

- A tag ruleset on GitHub that limits who may push v* tags, which would stop the mirror's deploy key too, or let through anyone who holds it.
- A custom deployment protection rule, a GitHub App that checks each tag against Azure DevOps before the publish job runs, which needs an app hosted somewhere that can reach both.
- Publishing with no approval, as before, which leaves nuget.org one leaked deploy key away.

## Consequences

- A release reaches nuget.org only after the maintainer approves its publish job, so a tag the mirror pushes while the maintainer is away waits.

## What a team would change

- A second maintainer as nuget-org's required reviewer, with Prevent self-review on and administrators unable to bypass it, so no one approves their own release.
