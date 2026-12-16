terraform {
  required_version = ">= 1.7"

  # The state is a blob in an Azure Storage account that no Terraform root manages. init.sh passes
  # the account, container and key, and use_azuread_auth keeps every call on Entra ID
  # (docs/adr/0020-terraform-state-in-azure-storage-and-a-pinned-apply.md).
  backend "azurerm" {
    use_azuread_auth = true
  }

  required_providers {
    azuredevops = {
      source  = "microsoft/azuredevops"
      version = "~> 1.0"
    }
    azuread = {
      source  = "hashicorp/azuread"
      version = "~> 3.0"
    }
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.0"
    }
  }
}

# By hand, these sign in as you: azuredevops with your PAT, and azuread and azurerm with your
# admin account through az login. From the pipeline, all three sign in as groundwerk-azdo
# through azdo-service-connection (IAC-12). A run by hand reaches the state through az login too,
# with the data role that infra/bootstrap/state-storage.sh gives the account that runs it.
# azuredevops takes the organization's address from AZDO_ORG_SERVICE_URL, which the pipeline sets
# from its run and the dev container builds from AZDO_ORG, so no file names the organization
# (docs/adr/0022-the-azure-devops-organization-comes-from-where-each-tool-runs.md).
provider "azuredevops" {}

data "azuredevops_client_config" "current" {}

# The organization's address as the provider has it, from AZDO_ORG_SERVICE_URL, without a trailing
# slash, for the pool and the feed's address in Settings
locals {
  organization_url = trimsuffix(data.azuredevops_client_config.current.organization_url, "/")
}

provider "azuread" {}

provider "azurerm" {
  # azurerm registers no resource providers unless told to. The pool needs DevCenter and DevOpsInfrastructure, and the registry and its identities need ContainerRegistry and ManagedIdentity.
  resource_providers_to_register = ["Microsoft.ContainerRegistry", "Microsoft.DevCenter", "Microsoft.DevOpsInfrastructure", "Microsoft.ManagedIdentity"]

  features {}
}
