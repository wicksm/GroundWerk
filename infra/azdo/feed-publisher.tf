# The feed publisher (CICD-13), the identity that pushes GroundWerk.InnerSource's releases to feed
# innersource as groundwerk-feed-publisher, whose identity and seat are in identities.tf and
# azdo-access.tf. Its service connection, feed-publisher, and that connection's federated
# credential are made by hand, since this provider can't make that type of connection yet.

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
