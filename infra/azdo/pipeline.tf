# Pipeline apply-azdo-terraform: it plans every change on main to infra/azdo or its own YAML as
# groundwerk-azdo, and applies it once a member of the Reviewers group approves, which the run's
# requester can't (IAC-12, docs/adr/0016)

resource "azuredevops_serviceendpoint_azurerm" "azdo" {
  project_id                             = data.azuredevops_project.groundwerk.id
  service_endpoint_name                  = "azdo-service-connection"
  description                            = "Signs pipeline apply-azdo-terraform in as groundwerk-azdo (IAC-12)"
  service_endpoint_authentication_scheme = "WorkloadIdentityFederation"
  azurerm_spn_tenantid                   = data.azuread_client_config.current.tenant_id
  azurerm_subscription_id                = data.azurerm_subscription.current.subscription_id
  azurerm_subscription_name              = data.azurerm_subscription.current.display_name

  credentials {
    serviceprincipalid = azuread_application_registration.azdo.client_id
  }

  lifecycle {
    prevent_destroy = true
  }
}

# Only a run from main may use the connection, so a branch can't borrow its power
resource "azuredevops_check_branch_control" "azdo_connection" {
  project_id               = data.azuredevops_project.groundwerk.id
  display_name             = "Only main"
  target_resource_id       = azuredevops_serviceendpoint_azurerm.azdo.id
  target_resource_type     = "endpoint"
  allowed_branches         = "refs/heads/main"
  verify_branch_protection = true
}

# The IDs the pipeline signs in with, none of them secret, and the HCP token, a secret you add
# to the group by hand so it never reaches Terraform's state
resource "azuredevops_variable_group" "azdo" {
  project_id   = data.azuredevops_project.groundwerk.id
  name         = "azdo"
  description  = "Sign-in IDs for pipeline apply-azdo-terraform (IAC-12)"
  allow_access = false

  variable {
    name  = "ARM_CLIENT_ID"
    value = azuread_application_registration.azdo.client_id
  }

  variable {
    name  = "ARM_TENANT_ID"
    value = data.azuread_client_config.current.tenant_id
  }

  variable {
    name  = "ARM_SUBSCRIPTION_ID"
    value = data.azurerm_subscription.current.subscription_id
  }

  variable {
    name  = "ARM_ADO_PIPELINE_SERVICE_CONNECTION_ID"
    value = azuredevops_serviceendpoint_azurerm.azdo.id
  }

  lifecycle {
    # Terraform leaves the variables alone once the group exists, so it keeps the HCP token
    ignore_changes = [variable]
  }
}

# Only a run from main may use the group, so a branch can't reach the HCP token. A push to any
# branch can start this pipeline with that branch's copy of its YAML (ADR 0006).
resource "azuredevops_check_branch_control" "azdo_variables" {
  project_id               = data.azuredevops_project.groundwerk.id
  display_name             = "Only main"
  target_resource_id       = azuredevops_variable_group.azdo.id
  target_resource_type     = "variablegroup"
  allowed_branches         = "refs/heads/main"
  verify_branch_protection = true
}

resource "azuredevops_build_definition" "azdo" {
  project_id = data.azuredevops_project.groundwerk.id
  name       = "apply-azdo-terraform"

  repository {
    repo_type   = "TfsGit"
    repo_id     = azuredevops_git_repository.repo["GroundWerk"].id
    branch_name = "refs/heads/main"
    yml_path    = "pipelines/apply-azdo-terraform.yml"
  }

  ci_trigger {
    use_yaml = true
  }
}

# Only this pipeline may use the connection, the variable group and the azdo environment
resource "azuredevops_pipeline_authorization" "azdo" {
  for_each = {
    endpoint      = azuredevops_serviceendpoint_azurerm.azdo.id
    variablegroup = azuredevops_variable_group.azdo.id
    environment   = azuredevops_environment.env["azdo"].id
  }

  project_id  = data.azuredevops_project.groundwerk.id
  type        = each.key
  resource_id = each.value
  pipeline_id = azuredevops_build_definition.azdo.id
}
