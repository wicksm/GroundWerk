# Stored credentials

Each credential that GroundWerk stores, or that an outside service holds for it. No value is ever written here.

Pipeline check-credential-expiry reads the table below every Monday at 12:00 UTC and fails, naming each credential, when one expires within 14 days, so its failure emails the developer. Each time you renew a credential, update its date here.

| Credential | Where it's kept | Who renews it, and how | Expires |
|---|---|---|---|
| SonarQube Cloud's analysis token | Service connection sonarqube-cloud | The developer: signed in to SonarQube Cloud as the CI-only user, make a token good for 90 days, put it in the service connection, then revoke the old one | 2027-02-13 |
| Azure DevOps token sonarqube-cloud, for SonarQube Cloud's PR decoration | SonarQube Cloud's settings for the organization | The developer, whose personal access token it is: extend its end date in Azure DevOps, which keeps its value | 2027-01-25 |
| Azure DevOps token claude-boards, for Claude's threads | A network secret in Claude's cloud environment, which adds it to each call so Claude never sees it | The developer, whose personal access token it is: extend its end date in Azure DevOps, which keeps its value | 2027-01-04 |
| The mirror's three GitHub deploy keys | Secure files github-mirror-GroundWerk, github-mirror-GroundWerk.PipelineTemplates and github-mirror-GroundWerk.InnerSource | The developer, to replace one: make a new key pair, add its public key to that GitHub repo's deploy keys with write access, replace the secure file, then delete the old key | Doesn't expire |

## Sign-ins with nothing that expires

These sign in without a stored credential:

- The service connections that sign in with workload identity federation: azdo-service-connection, registry-pull, registry-push, ai-developer, renovate and feed-publisher.
- Terraform's state in Azure Storage, which apply-azdo-terraform reaches through azdo-service-connection, and a run by hand through az login, each with Storage Blob Data Contributor on its container ([ADR 0020](adr/0020-terraform-state-in-azure-storage-and-a-pinned-apply.md)).
- The AI developer's Claude API access, which Anthropic grants in exchange for an Entra token ([ADR 0006](adr/0006-ai-developer-signs-in-with-workload-identities.md)).
- nuget.org, through Trusted Publishing from the GitHub copy of GroundWerk.InnerSource, whose environment keeps only the nuget.org account's name, as a secret ([ADR 0014](adr/0014-releases-go-to-nuget-org-from-github.md)).
- The container registry's two managed identities.
