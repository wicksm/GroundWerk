# main's branch policy on every repo, the SOC 2 evidence (SDLC-5).
# The PR builds of GroundWerk and GroundWerk.InnerSource join it at the end of this file.

resource "azuredevops_branch_policy_min_reviewers" "main" {
  for_each   = azuredevops_git_repository.repo
  project_id = data.azuredevops_project.groundwerk.id
  blocking   = true

  settings {
    reviewer_count               = 1
    submitter_can_vote           = false
    last_pusher_cannot_approve   = true
    on_push_reset_approved_votes = true # so what merges is what was approved

    scope {
      repository_id  = each.value.id
      repository_ref = "refs/heads/main"
      match_type     = "Exact"
    }
  }
}

# Every PR into main needs an approval from a member of Reviewers too, so an approval from anyone
# else, the AI developer's included, is never enough. You add the group's members by hand, and
# Terraform leaves them as they are, so the code names no one.
resource "azuredevops_group" "reviewers" {
  scope        = data.azuredevops_project.groundwerk.id
  display_name = "Reviewers"
  description  = "Approve PRs into main, each of which needs one of them (SDLC-5)"
}

resource "azuredevops_branch_policy_auto_reviewers" "main" {
  for_each   = azuredevops_git_repository.repo
  project_id = data.azuredevops_project.groundwerk.id
  blocking   = true

  settings {
    auto_reviewer_ids  = [azuredevops_group.reviewers.group_id]
    submitter_can_vote = false
    message            = "Every PR into main needs an approval from a member of Reviewers."

    scope {
      repository_id  = each.value.id
      repository_ref = "refs/heads/main"
      match_type     = "Exact"
    }
  }
}

resource "azuredevops_branch_policy_work_item_linking" "main" {
  for_each   = azuredevops_git_repository.repo
  project_id = data.azuredevops_project.groundwerk.id
  blocking   = true

  settings {
    scope {
      repository_id  = each.value.id
      repository_ref = "refs/heads/main"
      match_type     = "Exact"
    }
  }
}

resource "azuredevops_branch_policy_comment_resolution" "main" {
  for_each   = azuredevops_git_repository.repo
  project_id = data.azuredevops_project.groundwerk.id
  blocking   = true

  settings {
    scope {
      repository_id  = each.value.id
      repository_ref = "refs/heads/main"
      match_type     = "Exact"
    }
  }
}

# Squash merges only (SDLC-8)
resource "azuredevops_branch_policy_merge_types" "main" {
  for_each   = azuredevops_git_repository.repo
  project_id = data.azuredevops_project.groundwerk.id
  blocking   = true

  settings {
    allow_squash                  = true
    allow_basic_no_fast_forward   = false
    allow_rebase_and_fast_forward = false
    allow_rebase_with_merge       = false

    scope {
      repository_id  = each.value.id
      repository_ref = "refs/heads/main"
      match_type     = "Exact"
    }
  }
}

# GroundWerk's PR build: pipeline build-groundwerk has to pass on the PR's merge for any change
# outside docs and Markdown files (CICD-10, GATE-1, GATE-6, docs/adr/0008)
resource "azuredevops_branch_policy_build_validation" "build_groundwerk" {
  project_id = data.azuredevops_project.groundwerk.id
  blocking   = true

  settings {
    display_name        = "build-groundwerk"
    build_definition_id = azuredevops_build_definition.build_groundwerk.id
    filename_patterns   = ["/*", "!/docs/*", "!*.md"]

    scope {
      repository_id  = azuredevops_git_repository.repo["GroundWerk"].id
      repository_ref = "refs/heads/main"
      match_type     = "Exact"
    }
  }
}

# GroundWerk.InnerSource's PR build: pipeline build-innersource must pass on the PR's merge for any
# change outside Markdown files (CICD-10, CICD-13, GATE-1, GATE-6, docs/adr/0009)
resource "azuredevops_branch_policy_build_validation" "innersource_ci" {
  project_id = data.azuredevops_project.groundwerk.id
  blocking   = true

  settings {
    display_name        = "build-innersource"
    build_definition_id = azuredevops_build_definition.innersource_ci.id
    filename_patterns   = ["/*", "!*.md"]

    scope {
      repository_id  = azuredevops_git_repository.repo["GroundWerk.InnerSource"].id
      repository_ref = "refs/heads/main"
      match_type     = "Exact"
    }
  }
}
