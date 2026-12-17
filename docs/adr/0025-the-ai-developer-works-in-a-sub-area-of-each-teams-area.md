# 25. The AI developer works in a sub-area of each team's area

Status: Accepted

## Context

An area path says which team owns a work item, and the board's queries, dashboards and reports group work by area. The project's areas are Platform, Domain and AI, all made in Project settings, and AI holds work on the skill and the AI developer itself. Story 85 limited the AI Developers group's Edit work items to the areas in infra/azdo/ai-developer.tf's list, then only AI, and had the AI developer's program refuse an item anywhere else before the agent starts ([ADR 0006](0006-ai-developer-signs-in-with-workload-identities.md)). So a story for the AI developer had to be filed under AI, whichever team owned it, and the board counted it as AI's work.

This ADR amends [ADR 0006](0006-ai-developer-signs-in-with-workload-identities.md), whose Decision limits the group's Edit work items to the areas in infra/azdo/ai-developer.tf's list.

## Decision

```mermaid
flowchart TD
    root["GroundWerk"] --> platform["Platform"]
    root --> domain["Domain"]
    root --> ai["AI: work on the skill<br>and the AI developer"]
    platform --> psub["AI Developer"]
    domain --> dsub["AI Developer"]
    group["AI Developers group"] -->|"may edit work items"| psub
    group -->|"may edit work items"| dsub
```

- Each team's area has a sub-area named AI Developer, today GroundWerk\Domain\AI Developer and GroundWerk\Platform\AI Developer. infra/azdo/ai-developer.tf's list names them, and the AI Developers group may edit work items only in them and the areas under them.
- A story or bug for the AI developer goes in its team's sub-area, so it still counts under that team's area.
- Area AI has no sub-area, so the AI developer never takes a story about its own controls.
- Settings carries the list to the AI developer's program, which refuses an item outside those sub-areas before the agent starts or anything changes, as story 85 set up.
- The sub-areas are made in Project settings, as the teams' areas were, and Terraform holds the list and the grants.

## Alternatives considered

- One flat area, AI, as story 85 had it. It was the quickest way to prove the boundary, but it files every story for the AI developer under AI, whichever team owns it.
- A tag or an assignment instead of an area, checked by the program alone. It's simpler and leaves the areas as they are, but a tag isn't a permission, so if text in a story steered the agent past the program, Azure DevOps would let it edit any item.
- Edit work items everywhere, as before story 85, with the controls only on what ships: main's policy and the reviewers each of the AI developer's PRs needs. That leaves every item on the board open to a steered agent.
- Making the sub-areas in Terraform, with the provider's azuredevops_area. It takes the parent's node number, and Domain and Platform were made by hand, so Terraform would first have to import them or hold their numbers. The area tree can move to Terraform as a whole later.

## Consequences

- The AI developer's stories count under the team that owns them, so the board's rollups stay right, and the tag ai-developer still marks the stories it took.
- A new team's area needs its AI Developer sub-area made in Project settings and one line in infra/azdo/ai-developer.tf's list.
- A change to the area tree by hand fails closed: a renamed, moved or deleted sub-area no longer matches the program's list, so the program refuses its items, and a sub-area made by hand has no grant until the list names it.
- Items already in area AI stay there.
