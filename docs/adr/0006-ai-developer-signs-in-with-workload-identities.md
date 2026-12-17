# 6. The AI developer signs in with workload identities and pushes only its own branches

Status: Accepted, amended by [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md), under which variable group azdo holds no secret, and by [ADR 0025](0025-the-ai-developer-works-in-a-sub-area-of-each-teams-area.md), under which the AI developer works in a sub-area of each team's area

## Context

AI-5 has an AI developer take a user story or bug to a PR with no one watching. It's a Claude Agent SDK program in tools/ai-developer that pipeline run-ai-developer runs on the project's Managed DevOps Pool. It runs code it writes, since the tests it adds run in dotnet test, so whatever the run can reach, that code can reach too. It has to sign in to Azure DevOps, where a service principal can't have a personal access token, and to the Claude API. It must not be able to push to main, run a pipeline or reach a secret.

## Decision

```mermaid
flowchart LR
    person["A person tags<br>the item ai-developer<br>and runs the pipeline"] --> step["Pipeline run-ai-developer<br>on main, through service<br>connection ai-developer"]
    step -->|"workload identity<br>federation"| entra["Entra ID signs in<br>groundwerk-ai-developer"]
    entra -->|"two tokens,<br>about an hour each"| agent["The agent in<br>tools/ai-developer"]
    agent -->|"Claude token,<br>exchanged by Anthropic"| claude["Claude API workspace<br>with a $100<br>monthly limit"]
    agent -->|"Azure DevOps token:<br>pushes only<br>branches it made"| branch["Its item's branch<br>and PR in GroundWerk"]
    agent --x|"Contribute denied"| main["main"]
    branch -->|"a Senior Reviewer and<br>a Reviewer approve it,<br>and a person completes it"| main
```

- It signs in as groundwerk-ai-developer through the ai-developer service connection, of the Azure DevOps type, which uses workload identity federation, so nothing it uses is stored. The pipeline step asks the Azure CLI for two Entra tokens: one for Azure DevOps, which git push and the Azure DevOps MCP server use, and one for the claude-api-audience app registration, which Anthropic's workload identity federation exchanges for Claude API access in the ai-developer Console workspace. That workspace has a $100 monthly spend limit, and the run stops when the credits run out instead of retrying.
- Its permissions come from the AI Developers group: Readers, plus Create branch and Contribute to pull requests on GroundWerk, Contribute denied on main, and Edit work items only in the areas listed in infra/azdo/ai-developer.tf, today AI. A branch's creator gets Contribute on that branch alone, so it pushes only to branches it made. It can't complete a PR into main, so a person completes its PRs. *Amended by [ADR 0025](0025-the-ai-developer-works-in-a-sub-area-of-each-teams-area.md): the areas are now a sub-area named AI Developer under areas Domain and Platform, and no longer area AI.*
- A story or bug for the AI developer goes in one of those areas. Its program refuses an item in any other area before the agent starts or anything changes, and the group's permissions would refuse the edit anyway, since its Edit work items covers only those areas. The agent's work item tool may only read, which the guard enforces, so only the program changes the item.
- Each PR it opens needs two approvals: one from a member of Senior Reviewers, the group its program makes the PR's required reviewer, and one from a member of Reviewers, which main's policy requires on every PR. A push to a PR's branch takes back its approvals. Both groups' members are added by hand, and no account is in both, since one account in both would approve its PRs alone.
- Only pipeline run-ai-developer may use the connection, and only from main. The pipeline has no CI trigger, so a person runs it by hand, and it takes only an item a person has tagged ai-developer.
- Each run gives the agent a fixed list of tools and a hook that lets it push only its item's branch and open only that item's PR. These steer the agent, and the Azure DevOps permissions above are the boundary.
- What the agent writes is untrusted in the run's log too, since Azure Pipelines runs a ##vso logging command found anywhere in a line of a step's output. So the program prints the agent's text with each ##vso turned into **vso, as Azure Pipelines does to a commit message it puts in a variable, and the step that runs the program allows only restricted commands and sets no variables. The step after it uploads the run's summary, which a restricted step can't.
- A push to any branch can start a pipeline with that branch's copy of its YAML, and that copy can add its own triggers. So a pipeline that can reach a secret or a service connection keeps it behind an Only main check. apply-azdo-terraform's service connection already had one, and its HCP token moves from a pipeline variable into the azdo variable group, which gets one too. *Amended by [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md): the HCP token is gone, since the state moved to Azure Storage, and the group keeps its Only main check.*

## Alternatives considered

- A Claude Console API key in a pipeline secret, which is a stored secret that every run of the pipeline can read, including a run of a branch's copy of its YAML.
- A personal access token for Azure DevOps, which a service principal can't have, and which would be a stored secret too.
- Contribute on the whole repo, which would let it push to anyone's branch, so its code could land in another person's PR.
- Claude Code's own permission prompts, which no one is there to answer.

## Consequences

- Code the agent runs can read both of its tokens. Each lasts about an hour, and the Claude one can spend only what the workspace's limit allows.
- Restricted commands still let a step log issues, set its own result and mask values, so code the agent runs could still add warnings or errors to the run or change its step's result. Nothing it prints while that step runs can set a variable, change PATH or upload a file.
- It can still vote on other people's PRs, since Contribute to pull requests includes voting, but its approval is never enough, since every PR into main also needs an approval from a member of Reviewers.
- Its program, not a policy, makes Senior Reviewers its PRs' required reviewer, so code the agent runs could take that group off a PR with the token it can read. main's policy, which requires Reviewers, is the limit it can't change.
- Edit work items covers only the areas in infra/azdo/ai-developer.tf's list, so text in an item can't steer the agent into editing items elsewhere on the board, and adding an area is a reviewed change.
- The connection's sign-in can't get new tokens once its 10-minute assertion expires, so the program gets both tokens first. They outlast the step's 45-minute timeout, and a longer run would need the task's keepAzSessionActive option.
- The pool's agents start empty, so each run downloads Claude Code, about 330 MB.
- @azure-devops/mcp 2.11.0 brings packages with high-severity advisories in code it doesn't use here, its interactive sign-in and its HTTP server. The pipeline installs with install scripts off.
- Changing the azdo variable group's variables in Terraform would empty the HCP token, so Terraform ignores them once the group exists. *Amended by [ADR 0020](0020-terraform-state-in-azure-storage-and-a-pinned-apply.md): the group holds no secret now, and Terraform still ignores its variables, since its own inputs are added to the group by hand.*
