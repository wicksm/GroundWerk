# The feed publisher (CICD-13), the identity that pushes GroundWerk.InnerSource's releases to feed
# innersource as groundwerk-feed-publisher, whose identity and seat are in identities.tf and
# azdo-access.tf. Its service connection, feed-publisher, and that connection's federated
# credential are made by hand, since this provider can't make that type of connection yet. Only
# build-innersource may use the connection, and only in a run that extends the ci template at a
# listed tag, from main or a version tag (docs/adr/0015).

# The ci template's tags whose stages/ci.yml may use the connection. A Required template check goes
# by the ref's name (the wiki page "Required template check with two entries"), so add a new tag of
# the template here before a repo that pushes moves its pin to it, or that repo's next release
# fails the check. settings.tf writes the list to Settings as feedPublisherTemplateRefs, for
# build-innersource to pass to the ci template, so the PR that moves its pin fails until the tag is
# here. A tag comes off the list once no pipeline that pushes pins it.
locals {
  feed_publisher_template_tags = ["v3.0.0", "v3.1.0"]
}

# Like AI Developers and Renovate, the feed publisher has a group of its own, which holds its role
# on the feed and reads the project like any Reader
resource "azuredevops_group" "feed_publishers" {
  scope        = data.azuredevops_project.groundwerk.id
  display_name = "Feed Publishers"
  description  = "The identity that pushes releases to feed innersource (CICD-13)"
}

resource "azuredevops_group_membership" "feed_publishers" {
  group   = azuredevops_group.feed_publishers.descriptor
  members = [azuredevops_service_principal_entitlement.feed_publisher.descriptor]
  mode    = "overwrite" # Terraform made this group, so its members are exactly these
}

resource "azuredevops_group_membership" "feed_publishers_read" {
  group   = data.azuredevops_group.readers.descriptor
  members = [azuredevops_group.feed_publishers.descriptor]
  mode    = "add"
}

# It pushes GroundWerk.InnerSource's releases to feed innersource. Contributor is Feed Publisher.
resource "azuredevops_feed_permission" "innersource_feed_publishers" {
  feed_id             = azuredevops_feed.innersource.id
  project_id          = data.azuredevops_project.groundwerk.id
  role                = "contributor"
  identity_descriptor = azuredevops_group.feed_publishers.descriptor
}

# The service connection you made by hand
data "azuredevops_serviceendpoint_generic_v2" "feed_publisher" {
  project_id = data.azuredevops_project.groundwerk.id
  name       = "feed-publisher"
}

# Only a run that extends the ci template at one of the listed tags may use the connection
resource "azuredevops_check_required_template" "feed_publisher_connection" {
  project_id           = data.azuredevops_project.groundwerk.id
  target_resource_id   = data.azuredevops_serviceendpoint_generic_v2.feed_publisher.id
  target_resource_type = "endpoint"

  dynamic "required_template" {
    for_each = local.feed_publisher_template_tags
    content {
      repository_type = "azuregit"
      # The check compares the repository's name as the pipeline's resources write it, and build-innersource.yml names it without its project.
      repository_name = "GroundWerk.PipelineTemplates"
      repository_ref  = "refs/tags/${required_template.value}"
      template_path   = "stages/ci.yml"
    }
  }
}

# Refuses a run from a PR or any other branch. It allows main because the check verifies every repo
# a run reads, and a tag's run reads the Settings repo at main. It doesn't verify branch
# protection, since a tag has no branch policies.
resource "azuredevops_check_branch_control" "feed_publisher_connection" {
  project_id               = data.azuredevops_project.groundwerk.id
  display_name             = "Only main and version tags"
  target_resource_id       = data.azuredevops_serviceendpoint_generic_v2.feed_publisher.id
  target_resource_type     = "endpoint"
  allowed_branches         = "refs/heads/main,refs/tags/v*"
  verify_branch_protection = false
}

# Only this pipeline may use the connection
resource "azuredevops_pipeline_authorization" "feed_publisher_connection" {
  project_id  = data.azuredevops_project.groundwerk.id
  type        = "endpoint"
  resource_id = data.azuredevops_serviceendpoint_generic_v2.feed_publisher.id
  pipeline_id = azuredevops_build_definition.innersource_ci.id
}
