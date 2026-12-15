# 16. One identity applies Terraform everywhere, and a Reviewer approves each apply

Status: Accepted, amended by [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md), under which the apply's path stores no secret

## Context

Pipeline apply-azdo-terraform applies infra/azdo, which manages Azure DevOps, Entra ID and Azure, so the identity it signs in as can change more than any other in the project. That identity is groundwerk-azdo, which signs in through service connection azdo-service-connection with workload identity federation, so it holds no secret. Every change it applies has passed a PR that a Reviewer approved, but the apply itself waited for an approval from Project Administrators that the person whose merge started the run could give. So one account could change and apply, and nothing said why the identity needs each of its grants.

## Decision

```mermaid
flowchart LR
    pr["A PR into main,<br>approved by a Reviewer"] --> plan["apply-azdo-terraform<br>plans on main"]
    plan --> gate{"A Reviewer approves<br>environment azdo, never<br>whoever started the run"}
    gate --> apply["The apply signs in<br>as groundwerk-azdo"]
    apply -->|"Project Collection<br>Administrators"| azdo["Azure DevOps"]
    apply -->|"only the registrations<br>it owns"| entra["Entra ID"]
    apply -->|"Contributor, and role grants<br>that can't include Owner"| azure["The Azure subscription"]
```

- A member of the Reviewers group approves each run into environments azdo, st and pr, and the run's requester can't, so no one approves a change they started. One approval resource covers all three, so st and pr follow the rule before anything deploys to them.
- One identity, groundwerk-azdo, applies all of infra/azdo. In a lab run by one person, splitting it would add sign-ins, states and pipelines without adding a second person to review either side. What contains it instead: only apply-azdo-terraform may use its connection, its variable group and environment azdo, and the connection and the variable group only from main, so only reviewed code reaches it, and each apply now waits for a Reviewer too.
- Its grants, what each is for and what limits it:

| Grant | What it's for | What limits it | Granted in |
|---|---|---|---|
| Project Collection Administrators, in Azure DevOps | Changing repos, policies, feeds' roles, service connections and their checks, and environments | Only apply-azdo-terraform may use its connection, from main, after a Reviewer approves the PR and the apply | infra/azdo/azdo-access.tf |
| A Basic seat | Using Azure DevOps, Repos included | Nothing beyond its groups | infra/azdo/azdo-access.tf |
| Readers, in the project | Microsoft requires whoever creates a pool to be a member of each project it serves | Read only | infra/azdo/pool.tf |
| Settings Writers | Writing Settings' variables.yml straight to main, past its policy | The Settings repo only | infra/azdo/settings.tf |
| Administrator on the pool's organization-level copy, through Project Collection Administrators | Managing the Managed DevOps Pool | Set by hand once, since the provider can't set it | Noted in infra/azdo/pool.tf |
| Microsoft Graph's Application.Read.All | Reading app registrations | Read only | infra/azdo/identities.tf |
| Microsoft Graph's Application.ReadWrite.OwnedBy | Making the AI developer's, Renovate's, the feed publisher's and the Claude audience's registrations | Changes only the registrations it owns. Its own registration has no owners, so only an admin can change it or its federated credential | infra/azdo/identities.tf, infra/azdo/ai-developer.tf |
| Contributor, at subscription scope | Making and changing the project's Azure resources, such as the registry and the pool | Can't grant roles | infra/azdo/identities.tf |
| Role Based Access Control Administrator, at subscription scope | Granting the registry's two managed identities their roles | A condition stops it granting or removing Owner, Role Based Access Control Administrator or User Access Administrator | infra/azdo/identities.tf |

*Amended by [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md): it also holds Storage Blob Data Contributor on the state's container, which infra/bootstrap/state-storage.sh gives it, not Terraform.*

## Alternatives considered

- Splitting the identity now, one for Azure DevOps and one for Azure and Entra ID. That's what a team would do (below), but here it adds a second pipeline and state with no second person to review either.
- Leaving the requester able to approve, which let one account merge and apply its own change.
- An approval on azdo-service-connection instead of the environment. The plan signs in through it too, so every run would wait, even one with nothing to apply.

## Consequences

- Each apply needs Azure Reviewer, the Reviewers group's one member. If Azure Reviewer's own action starts a run, it can't approve that run, so the developer runs apply-azdo-terraform again from main, and Azure Reviewer approves that run.
- Two accounts of one person stand in for two people, so in this lab the rule shows the control more than it enforces it.
- Through Project Collection Administrators, groundwerk-azdo is also an owner of every feed, so apply-azdo-terraform could push to feed innersource ([ADR 0015](0015-only-version-tags-push-to-the-feed.md)). It can also change any check, this approval and feed-publisher's included, but only through a change to infra/azdo that a Reviewer approves twice: in its PR and at its apply.
- Terraform run by hand signs in as the developer's own account (infra/azdo/versions.tf) and needs neither approval. *Amended by [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md): it reaches the state through az login, with Storage Blob Data Contributor on the state's container.*
- The one stored secret on this path is HCP Terraform's token, in variable group azdo, which only apply-azdo-terraform may use, and only from main ([ADR 0006](0006-ai-developer-signs-in-with-workload-identities.md)). *Amended by [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md): the token is gone, so this path stores no secret.*

## What a team would change

- One identity for Azure DevOps and one for Azure and Entra ID, each with its own state, service connection and approval, so a change to a branch policy can't reach a role assignment, and the reverse.
- Contributor on the resource groups Terraform manages, rather than on the whole subscription.
- Collection-level rights, such as seats, in an identity of their own that changes rarely, with the everyday identity a Project Administrator.
- A Reviewers group of several people, where no one approves their own change, and applies only from the pipeline, with only plan run by hand.
