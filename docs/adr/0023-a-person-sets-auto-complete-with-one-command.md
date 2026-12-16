# 23. A person sets each PR's auto-complete with one command, and the bots still can't complete a PR

Status: Accepted

## Context

AGENTS.md asks that every PR into main be completed with a squash merge whose message is "Merged PR N: " and the PR's title, so main's history, which the mirror puts on GitHub, keeps only titles. The story skill sets that auto-complete, as the developer's own account, when it opens a PR. Renovate's and the AI developer's PRs couldn't get it that way. main denies both bots Contribute ([ADR 0006](0006-ai-developer-signs-in-with-workload-identities.md), [ADR 0010](0010-renovate-and-minimum-versions.md)), and Azure DevOps completes a PR as whoever set its auto-complete, so a person completed each of them in the Complete dialog, whose message starts as the PR's title, its description and its linked work items. Of the 15 bot PRs people completed from November 1 to December 15, 13 kept that default, descriptions included.

## Decision

- tools/auto-complete/set-auto-complete.ts takes PR numbers and sets each PR's auto-complete as the account the Azure CLI is signed in as: a squash merge, the message "Merged PR N: " and the PR's title, the source branch deleted and the PR's work items left as they are. It reads each PR back and says whether every option took.
- A person runs it on each of Renovate's and the AI developer's PRs, and on any PR opened outside the story skill, before approving it. A person still approves every PR, and Azure DevOps completes it once main's policies pass, as the person who ran the command, so the rule in [ADR 0006](0006-ai-developer-signs-in-with-workload-identities.md) and [ADR 0010](0010-renovate-and-minimum-versions.md) that a person completes the bots' PRs holds.
- It only sets auto-complete. It never votes, approves or completes a PR, or bypasses a policy, and it prints no token.
- The bots' permissions don't change: main still denies them Contribute, so neither can complete a PR.

## Alternatives considered

- A third identity with Contribute on main in the three repos, whose job in run-renovate and run-ai-developer runs the command, so no person does. It needs a paid Basic seat, since Renovate's identity took the last free one ([ADR 0010](0010-renovate-and-minimum-versions.md)), a service connection and federated credential made by hand, and an identity that could complete any approved PR in three repos, to save one command for each bot PR.
- Lifting main's Contribute deny for both bots, so Renovate's platform automerge and the AI developer's program set their own auto-complete. The AI developer's job runs code its agent wrote, which [ADR 0006](0006-ai-developer-signs-in-with-workload-identities.md) keeps from completing a PR into main, and Renovate sets its PR's bare title as the message.
- The Complete dialog by hand, as before, whose default message carried the description into main's history in 13 of 15 bot PRs.

## Consequences

- A person runs one command for each bot PR before approving it, and main's history keeps only titles.
- The PR completes as the person who ran the command, as the story skill's PRs complete as the developer.
- If Renovate changes a PR's title after the command ran, the message keeps the old title until the command runs again, since Renovate updates only an auto-complete it set itself.
- A pipeline could run the same command later as a third identity, if bot PRs come often enough to pay for its seat, which would be a new ADR that amends this one.
