# 20. Terraform's state lives in Azure Storage outside any root, and the apply runs only the Terraform and providers the repo pins

Status: Accepted

## Context

infra/azdo's state lived in HCP Terraform, which held it and its lock and nothing else, since plans and applies run where Terraform runs: in apply-azdo-terraform, or wherever someone runs it by hand. In December 2026, HashiCorp reported unauthorized access to its CI systems, and then to HCP Terraform, which it suspended ([HCSEC-2026-64](https://discuss.hashicorp.com/t/hcsec-2026-64-security-update-regarding-hashicorp-ci-systems-updated-december-9-2026/78844)). apply-azdo-terraform's run of December 9 failed at terraform init, as runs had in HCP Terraform's November 20 outage. Every run carried a token of HCP Terraform's owners team, which can do anything in the organization, and it was the one stored secret on the apply's path ([ADR 0016](0016-one-identity-applies-terraform-and-a-reviewer-approves.md)).

The same bulletin asks Terraform users to pin providers with lock files, download only through official channels and avoid automated upgrades. apply-azdo-terraform checked Terraform's zip only against a checksum file from the same site, installed 1.17.1 while the dev container pins 1.17.2 by its hash ([ADR 0007](0007-one-dev-and-build-image.md)), and let terraform init pick up a provider that the lock file doesn't list.

This ADR amends [ADR 0006](0006-ai-developer-signs-in-with-workload-identities.md) and [ADR 0016](0016-one-identity-applies-terraform-and-a-reviewer-approves.md).

## Decision

```mermaid
flowchart LR
    admin["The admin account, once"] -->|"infra/bootstrap/state-storage.sh"| account["Storage account: shared keys off,<br>versioning, soft delete, a delete lock"]
    apply["apply-azdo-terraform on main,<br>Terraform 1.17.2 by its hash"] -->|"Entra ID, Storage Blob Data<br>Contributor on the container"| account
    person["A run by hand, through az login"] -->|"the same role"| account
```

- infra/azdo keeps its state in blob azdo.tfstate, in container tfstate of an Azure Storage account in GroundWerk's own subscription, through Terraform's azurerm backend with use_azuread_auth, so every read and write signs in through Entra ID. The account's shared key access is off, so no key reaches it either. A blob lease locks the state while a run holds it.
- infra/bootstrap/state-storage.sh makes the account, and the admin account runs it, never apply-azdo-terraform's identity. Whoever runs it sets TF_STATE_LOCATION, the region the account goes in, so no region is written in the repo. No Terraform root manages the account, so no plan of infra/azdo can change or destroy the store that holds its own state. The account is zone-redundant, takes TLS 1.2 and up, allows no anonymous access, keeps blob versions, keeps deleted blobs and containers for 30 days, has a CanNotDelete lock, and sends its blob logs to Log Analytics.
- apply-azdo-terraform's identity and the account that runs Terraform by hand get Storage Blob Data Contributor on the container, and nowhere wider. With it they can overwrite the state, but not delete its earlier versions, which takes Storage Blob Data Owner.
- Its names come from the workload, as infra/azdo's own do: resource group rg-<workload>-state and account st<workload>tfstate. infra/azdo/state-names.sh derives them once, and infra/azdo/init.sh passes them to terraform init as -backend-config values, so no file names the account, and the pipeline and people run init the same way.
- apply-azdo-terraform holds no HCP Terraform token, so the apply's path stores no secret.
- install-terraform.yml pins Terraform's SHA-256 beside its version, checks the zip against it and no longer downloads SHA256SUMS. Both values are the Dockerfile's: Terraform 1.17.2, and the hash it has pinned since November 13, which matches HashiCorp's signed SHA256SUMS for that release. So the pipeline and the dev container run the same Terraform, which moved the state and reads it.
- Both of apply-azdo-terraform's terraform init steps run with -lockfile=readonly, so they install only the providers, versions and hashes that the lock file on main records.

## Alternatives considered

- Staying on HCP Terraform with a new team token. It keeps an owners-team token in every run, and a third party that was breached in every apply, which has stopped this pipeline twice.
- OpenTofu. Another CLI couldn't have reached the state inside HCP Terraform either, and its azurerm backend works the same way. Its real difference is [client-side state encryption](https://opentofu.org/docs/language/state/encryption/), a separate decision.
- A hosted control plane such as Spacelift or env0, which puts another third party, its cost and its credentials in the apply's path.
- The storage account in infra/azdo itself, which would need its own state before it could exist, and would let a plan of infra/azdo destroy that state.
- A subscription of its own for the state, where apply-azdo-terraform's identity would hold only the data role. That identity can already change or delete everything the state describes, so a second subscription would guard the record more than the resources, and it's one more subscription to look after.
- Signing in to the account with its key or a SAS token, which is a stored secret again.
- Checking SHA256SUMS's signature with gpg in every run, which needs HashiCorp's key stored in the repo or fetched in the run, and gpg on the agent. A hash that a person checked against the signature once gives the same bytes in every run.

## Consequences

- No stored secret is on the apply's path. Its identity signs in through workload identity federation and reaches the state through Entra ID.
- The state's store is the project's to secure. No plan watches the account for drift, so the admin account runs the script again, which puts back any setting that can change in place and stops, naming any that can't: the kind, SKU, location and DNS endpoint type.
- A run that dies holding the lock leaves it held, since the lease doesn't expire. terraform force-unlock with the lock's ID clears it, or az storage blob lease break, once no run is alive.
- apply-azdo-terraform's identity keeps Contributor and Role Based Access Control Administrator on the whole subscription. So it could still turn the account's soft delete off, turn shared key access back on and use a key, or give itself Storage Blob Data Owner, and then delete the state's history. The lock only stops it deleting the account. A team would put the state where that identity holds only the data role.
- The state's history is the blob's versions. They stay until someone deletes them with Storage Blob Data Owner or the account's key, and a deleted one can be restored for 30 days, unless soft delete was turned off first.
- Every run still downloads Terraform from HashiCorp's releases site and the providers from its registry, so a HashiCorp outage can still stop an apply until the apply runs in the dev image, which holds Terraform, and the providers come from a mirror.
- Moving Terraform to a new version is one PR that changes its version and hash together in install-terraform.yml and in the Dockerfile, as [ADR 0007](0007-one-dev-and-build-image.md) asks of every tool the image pins, with the hash from that release's SHA256SUMS once its signature checks out against HashiCorp's key.
- Adding or upgrading a provider is a PR that commits the lock file that terraform init -backend=false, or terraform init -backend=false -upgrade, writes in the dev container. A change on main whose lock file misses a provider fails at the Plan stage's init and applies nothing.
- A run by hand needs Storage Blob Data Contributor on the container, through az login, and runs init.sh with TF_VAR_workload set.

## What a team would change

- The state in a subscription of its own, where the applying identity holds only the data role, so it can't change the account at all.
- A private endpoint for the account, with public network access off, once the apply runs on the Managed DevOps Pool inside the network.
- Alerts on the blob logs: any request that isn't signed in through Entra ID, any delete, and any write by anyone but the pipeline's identity.
- People's data role through Privileged Identity Management, and runs by hand limited to terraform plan -lock=false, with Storage Blob Data Reader.
- An internal mirror of Terraform's releases and providers, such as a [provider network mirror](https://developer.hashicorp.com/terraform/cli/config/config-file#provider-installation), so builds never reach HashiCorp's sites.
