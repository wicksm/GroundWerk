# 22. The Azure DevOps organization comes from where each tool runs

Status: Accepted

## Context

[ADR 0012](0012-environment-names-come-from-settings.md) put this environment's names in Settings but kept the Azure DevOps organization's name in the files, since Settings reaches only a pipeline's YAML, and Terraform's files, Renovate's config and the coding agent's MCP config are read outside a pipeline too. This ADR amends [ADR 0012](0012-environment-names-come-from-settings.md). On December 9 the name was on 11 lines in 7 files of GroundWerk and GroundWerk.InnerSource: in the organization's address, in the feed's address built from it, and in the names and a project key of the HCP Terraform and SonarQube Cloud organizations, which share it here. [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md) took HCP Terraform's out with its cloud block. The name isn't a secret, since every sign-in still goes through Entra ID. But the kit is meant to be copied, and a copy in another organization had to find and change every line.

## Decision

- No tracked file names the Azure DevOps organization, or this environment's SonarQube Cloud organization.
- A pipeline takes the organization's address from its run, which Azure DevOps sets as System.CollectionUri. apply-azdo-terraform gives it to Terraform's azuredevops provider as AZDO_ORG_SERVICE_URL, and Renovate's config reads it as SYSTEM_COLLECTIONURI, as the AI developer already does.
- Terraform takes the address from its provider, through the azuredevops_client_config data source, for the Managed DevOps Pool and for the feed's address it writes to Settings.
- In the dev container it comes from AZDO_ORG, which each developer sets once on the dev VM. devcontainer.json passes it in and builds AZDO_ORG_SERVICE_URL from it, for Terraform run by hand and Renovate's config check, and .mcp.json expands it for the Azure DevOps MCP server.
- SonarQube Cloud's organization, GroundWerk.InnerSource's project key and the feed's address come from Settings, as GroundWerk's project key does ([ADR 0012](0012-environment-names-come-from-settings.md)).

## Alternatives considered

- The name in the files, as [ADR 0012](0012-environment-names-come-from-settings.md) decided on December 4, which a copy changes on every line that holds it, in two repos, and which the mirror puts on GitHub.
- The organization's name in Settings too, which only a pipeline's YAML reads. Pipelines already know their organization from their run, so Settings would hold a second copy that could disagree with it.
- One variable for both organizations, since they share a name here, which breaks a copy whose SonarQube Cloud organization is named differently.
- The organization read from the clone's git remote, which only a script can do, so the MCP config, Terraform and Renovate's config would each need a wrapper.

## Consequences

- A copy of the kit sets AZDO_ORG on its dev VM and its own values in variable group azdo, and changes no file.
- Without AZDO_ORG, the Azure DevOps MCP server can't reach the organization, and Renovate's config check stops with a message that says to set it.
- Terraform run by hand takes the organization's address from AZDO_ORG_SERVICE_URL, which the dev container builds from AZDO_ORG, and asks for its four inputs unless TF_VAR_ variables set them.
- Commits from before this ADR still name the organization, on GitHub too, which is fine, since the name isn't a secret. Runs and logs show it to the project's members, as [ADR 0012](0012-environment-names-come-from-settings.md) says.
