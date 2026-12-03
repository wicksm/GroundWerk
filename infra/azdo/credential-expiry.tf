# Credential expiry (story 84). Pipeline check-credential-expiry reads docs/credentials.md every
# Monday and fails, naming each credential, when one expires within 14 days.
#
# A scheduled run of any pipeline that doesn't succeed, that one included, emails the developer
# through a notification subscription on the developer's own account, for a build that completes in
# this project whose reason contains Schedule and whose status isn't Succeeded. That subscription
# is made by hand with the REST API, since the azuredevops provider has no resource for
# notification subscriptions, as pool.tf notes for the pool's Administrator setting. Make it again
# by hand if it's ever removed.

# The pipeline, which runs on its schedule and when you run it, both from main. It has no CI
# trigger, so no push can start it, and it uses no service connection, variable group or other repo.
resource "azuredevops_build_definition" "credential_expiry" {
  project_id = data.azuredevops_project.groundwerk.id
  name       = "check-credential-expiry"

  repository {
    repo_type   = "TfsGit"
    repo_id     = azuredevops_git_repository.repo["GroundWerk"].id
    branch_name = "refs/heads/main"
    yml_path    = "pipelines/check-credential-expiry.yml"
  }
}
