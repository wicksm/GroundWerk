# 7. One image for the dev container and the build

Status: Accepted

Not built yet: Testcontainers, which a later story's container tests bring. *Built by [ADR 0026](0026-integration-tests-run-sql-server-in-a-container.md): the integration tests now run SQL Server with Testcontainers on every PR build.*

## Context

A build on a dev machine should use the same tools, at the same versions, as the pipeline's, so a failure in one can be reproduced in the other. Those tools are the .NET 10 SDK, the Azure CLI, kubectl, Helm, Terraform, SqlPackage, k6, Trivy, gitleaks, Node.js and the Aspire CLI. Integration tests start containers with Testcontainers, so wherever they run needs a Docker daemon. And main is mirrored to a public repo, so a secret has to be stopped before it's committed.

## Decision

- .devcontainer/Dockerfile builds one x64 image on Microsoft's .NET 10 SDK image for Ubuntu 24.04, pinned by digest. VS Code opens the repo in it as a dev container, and the build pipelines, build-groundwerk and build-innersource, run their jobs in it as container jobs, through the ci template. The other pipelines run on the pool or a Microsoft-hosted agent and install what they need that the agent lacks, such as Terraform in apply-azdo-terraform and gitleaks in mirror-to-github.
- Every tool is pinned to a version, and each one the Dockerfile downloads is checked against the SHA-256 its publisher lists, so the image changes only through a PR.
- The image stays root with no ENTRYPOINT, since a container job's agent adds its own user with groupadd and useradd before it runs a step. VS Code signs in to the dev container as ubuntu, the base image's user, through remoteUser in devcontainer.json.
- Containers that tests start run beside the image's container, not inside it. The dev container uses the dev VM's Docker through its socket, with the docker-outside-of-docker feature, and a container job maps the agent's socket with mapDockerSocket. Tests reach those containers at Testcontainers' Hostname and mapped port, the Docker host's address, never at localhost.
- The dev container shares the dev VM's network, through runArgs --network=host in devcontainer.json. Docker runs outside it, so the ports that the AppHost's containers, such as SQL Server, publish are on the VM's loopback, and Aspire's proxy in the dev container dials 127.0.0.1, which reaches them only when the two share a network. Unlike Testcontainers, Aspire picks that address itself, so it can't be pointed at the Docker host's.
- A pre-commit hook runs gitleaks on the staged changes. The image sets core.hooksPath in git's system config, so the hook runs in every clone in the container with no setup.
- The Aspire CLI is installed for ubuntu, at the Aspire.AppHost.Sdk version in global.json, for VS Code's Aspire extension and the AppHost's build. A container job's user gets it through dnx, as on a hosted agent.
- Every endpoint the AppHost makes has a fixed port, which Aspire labels for VS Code in the dev container, and devcontainer.json leaves every other port unforwarded, so VS Code's Ports tab lists the same ports each run.
- Claude Code's sign-in and settings, and NuGet's package cache, live in Docker volumes that a rebuild keeps. The dev VM's Azure CLI sign-in and SSH known_hosts are mounted into the container, so az, the Azure DevOps MCP server and git over SSH work as they do on the VM, with the SSH key still forwarded from the developer's own machine.
- GroundWerk.InnerSource and GroundWerk.PipelineTemplates are worked on in this dev container too, cloned beside GroundWerk. devcontainer.json mounts the dev VM's folder that holds GroundWerk at /workspaces, so the three repos sit side by side, as plain folders on the VM that a rebuild doesn't touch. VS Code opens each clone there, so their builds and commits get the same tools and hook, and neither repo needs a dev container of its own.

## Alternatives considered

- Microsoft's devcontainers/dotnet image, which is made for VS Code with a user of its own and gets each SDK patch later than the SDK image, or plain Ubuntu with .NET installed by hand.
- Docker-in-Docker, which runs a second Docker daemon in a privileged container, with an image cache and storage of its own that grow inside the container. The pipelines' container jobs use the host's Docker, so the dev container would no longer work the way they do, and the one image for dev and build would diverge.
- The dev container on its own network, as before, which leaves the AppHost unable to reach the containers it starts.
- Tools installed on each dev machine, which no pipeline shares and which drift apart.
- One copy of the Aspire CLI for every user, which hung for every user but its owner, since the CLI unpacks its dashboard and orchestrator beside itself and takes a lock there.
- A script that each clone runs to install the hook, which a clone can skip, or the pre-commit framework, which needs Python and a config file in each repo.
- A dev container of their own for GroundWerk.InnerSource and GroundWerk.PipelineTemplates, which would pull this image from a registry whose name stays out of the repos ([ADR 0012](0012-environment-names-come-from-settings.md)), or build it from a copy of the Dockerfile in each repo, which would drift.
- Their clones in a Docker volume at ~/repos, which a rebuild also keeps, but which puts them apart from GroundWerk and out of sight on the dev VM.

## Consequences

- To move a tool to a new version, change its version and checksum together. A change to Aspire.AppHost.Sdk in global.json changes ASPIRE_CLI_VERSION in the Dockerfile in the same PR.
- After a change to .devcontainer, VS Code needs Dev Containers: Rebuild Container.
- The dev container is a toolchain, not a sandbox. Through the Docker socket and the mounted sign-ins it can do what the dev VM's user can, so Claude Code in it keeps its permission prompts, as on the VM.
- The dev container shares the VM's network namespace and ports, so it has no isolation from the VM's network, and a port in use on the VM, such as one of the AppHost's fixed ports, clashes with the same port in the container. Two dev containers on one VM can't run the AppHost at once.
- Host networking works this way on a Linux Docker host, such as the dev VM. Docker Desktop runs containers in a VM of its own, so there it doesn't share the developer's machine's network in the same way.
- The AppHost's ports are the VM's own, so VS Code's port forwarding matters less: it's needed only to reach them from the developer's own machine.
- With the VM's network shared, a test that wrongly reaches a container at localhost passes in the dev container and fails only in a container job, which makes AGENTS.md's rule to use Testcontainers' Hostname matter more.
- Anything that listens on every address in the dev container listens on every address of the VM too, so it binds to localhost.
- The container sees all of the folder that holds GroundWerk, so that folder holds only the three repos. initializeCommand stops the container from starting while anything else is there, so a home folder's sign-ins or another project never show up in /workspaces.
- A commit holding a secret is refused in the container. The hook can be skipped with --no-verify, which AGENTS.md forbids, so only a check in the PR build can make it binding.
- A container job pulls its image from a registry, so the image has to be in one before a pipeline can run in it.
