# Architecture decision records

Each ADR here records one decision: its context, the decision, the alternatives it was chosen over and its consequences. An ADR may add a section, as [ADR 0016](0016-one-identity-applies-terraform-and-a-reviewer-approves.md) adds What a team would change. They're numbered in the order they were made, and a new one takes the next free number on main when its PR opens. Its PR is where it's proposed, so every ADR on main is accepted. Once an ADR is on main, its decision changes only through a new ADR that amends or supersedes it, never by editing its own words. A list in an ADR is a record as of its date, and the code holds the current one.

## What each status means

- **Accepted:** decided. If part of it isn't built yet, a line under the Status line says which part.
- **Accepted, amended by ADR N:** a later ADR changed part of it. The text keeps what was decided then, each part that changed ends with a note that links the ADR that changed it, and that ADR's Context says which ADRs it amends.
- **Superseded by ADR N:** a later ADR replaced all of it. None is yet.

## Requirement IDs

Some ADRs cite IDs such as AI-5, CICD-1, GATE-6, CODE-3, OBS-1 and DR-10. They name requirements in the project's own requirements list, which isn't in the repos. The sentence that cites one says what it asks for.

## The decisions

| ADR | Decision | Status | Built |
| --- | --- | --- | --- |
| [ADR 0001](0001-one-repo-one-solution.md) | One repo and one solution for everything GroundWerk ships | Accepted | Yes |
| [ADR 0002](0002-one-host-two-roles.md) | One Host, run as the API or the jobs | Accepted | Partly |
| [ADR 0003](0003-run-locally-with-the-apphost.md) | Run the solution locally with an Aspire AppHost | Accepted | Partly |
| [ADR 0004](0004-tests-make-their-own-always-encrypted-keys.md) | Tests make their own Always Encrypted keys | Accepted | Not yet |
| [ADR 0005](0005-one-build-script.md) | One build script, run the same way on every machine | Accepted | Yes |
| [ADR 0006](0006-ai-developer-signs-in-with-workload-identities.md) | The AI developer signs in with workload identities and pushes only its own branches | Accepted, amended by [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md) and [ADR 0025](0025-the-ai-developer-works-in-a-sub-area-of-each-teams-area.md) | Yes, as amended |
| [ADR 0007](0007-one-dev-and-build-image.md) | One image for the dev container and the build | Accepted | Yes |
| [ADR 0008](0008-pr-build-gates-on-sonarqube-and-gitleaks.md) | The PR build runs in the dev image and gates on SonarQube Cloud and gitleaks | Accepted, amended by [ADR 0009](0009-innersource-packages-and-releases.md) and [ADR 0014](0014-releases-go-to-nuget-org-from-github.md) | Yes, as amended |
| [ADR 0009](0009-innersource-packages-and-releases.md) | GroundWerk.InnerSource's packages go to their own feed and release by tag | Accepted, amended by [ADR 0014](0014-releases-go-to-nuget-org-from-github.md) and [ADR 0015](0015-only-version-tags-push-to-the-feed.md) | Yes, as amended |
| [ADR 0010](0010-renovate-and-minimum-versions.md) | Renovate opens upgrade PRs as its own identity, and builds hold to minimum versions | Accepted | Yes |
| [ADR 0011](0011-stories-go-to-prs-through-a-claude-code-skill.md) | People take stories to PRs through a Claude Code skill, which codes through a subagent | Accepted | Yes |
| [ADR 0012](0012-environment-names-come-from-settings.md) | Environment names come from a private Settings repo | Accepted, amended by [ADR 0022](0022-the-azure-devops-organization-comes-from-where-each-tool-runs.md) | Yes, as amended |
| [ADR 0013](0013-main-and-tags-are-mirrored-to-github.md) | Main and the tags are mirrored to GitHub with their whole history, the old names renamed and every address rewritten, through a deploy key per repo | Accepted | Yes |
| [ADR 0014](0014-releases-go-to-nuget-org-from-github.md) | Releases also go to nuget.org from GitHub, GroundWerk restores only from there, and only a push job signs in to the feed | Accepted, amended by [ADR 0015](0015-only-version-tags-push-to-the-feed.md) and [ADR 0024](0024-the-maintainer-approves-each-release-to-nuget-org.md) | Yes, as amended |
| [ADR 0015](0015-only-version-tags-push-to-the-feed.md) | Only a version tag's build pushes to the feed, as its own identity | Accepted | Yes |
| [ADR 0016](0016-one-identity-applies-terraform-and-a-reviewer-approves.md) | One identity applies Terraform everywhere, and a Reviewer approves each apply | Accepted, amended by [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md) | Yes, as amended |
| [ADR 0017](0017-the-dacpac-owns-the-schema.md) | The dacpac owns the schema, and EF Core maps it without migrations | Accepted, amended by [ADR 0027](0027-events-go-through-an-outbox-and-are-sent-at-least-once.md) | Yes, as amended |
| [ADR 0018](0018-how-a-handler-validates-saves-and-is-traced.md) | How a handler validates, saves and is traced | Accepted | Yes |
| [ADR 0019](0019-endpoints-are-minimal-apis.md) | Endpoints are minimal APIs, one class per resource | Accepted | Yes |
| [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md) | Terraform's state lives in Azure Storage outside any root, and the apply runs only the Terraform and providers the repo pins | Accepted | Yes |
| [ADR 0021](0021-a-package-version-covers-its-telemetry.md) | A package's version covers its telemetry, not only its public API | Accepted | Yes |
| [ADR 0022](0022-the-azure-devops-organization-comes-from-where-each-tool-runs.md) | The Azure DevOps organization comes from where each tool runs, so no file names it | Accepted | Yes |
| [ADR 0023](0023-a-person-sets-auto-complete-with-one-command.md) | A person sets each PR's auto-complete with one command, and the bots still can't complete a PR | Accepted | Yes |
| [ADR 0024](0024-the-maintainer-approves-each-release-to-nuget-org.md) | The maintainer approves each release to nuget.org | Accepted | Yes |
| [ADR 0025](0025-the-ai-developer-works-in-a-sub-area-of-each-teams-area.md) | The AI developer works in a sub-area of each team's area | Accepted | Yes |
| [ADR 0026](0026-integration-tests-run-sql-server-in-a-container.md) | The integration tests run SQL Server in a container, with the dacpac deployed | Accepted | Yes |
| [ADR 0027](0027-events-go-through-an-outbox-and-are-sent-at-least-once.md) | Events go through an outbox, and OutboxRelay sends each at least once | Accepted | Yes |
