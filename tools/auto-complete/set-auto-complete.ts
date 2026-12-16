// Sets each PR's auto-complete as the account the Azure CLI is signed in as: a squash merge whose
// message is "Merged PR N: " and the PR's title, the source branch deleted and the PR's work items
// left as they are. A person runs it on Renovate's and the AI developer's PRs, and on any PR opened
// outside the story skill, before approving it, so Azure DevOps completes the PR as that person
// once main's policies pass. It never votes on, approves or completes a PR, or bypasses a policy,
// and it prints no URL, name, token or ID but a PR's number
// (docs/adr/0023-a-person-sets-auto-complete-with-one-command.md).
//
// Run it as: node tools/auto-complete/set-auto-complete.ts <PR number> [<PR number> ...]

import { execFileSync } from "node:child_process";

const AZURE_DEVOPS = "499b84ac-1321-427f-aa17-267ca6975798"; // Azure DevOps in Entra ID
const MAIN = "refs/heads/main";
const API_VERSION = "api-version=7.1";

// A reason to stop. Its message holds no URL, name, token or ID but a PR's number.
export class Stop extends Error {}

export type CompletionOptions = {
  mergeStrategy?: string;
  mergeCommitMessage?: string;
  deleteSourceBranch?: boolean;
  transitionWorkItems?: boolean;
  bypassPolicy?: boolean;
};

export type PullRequest = {
  pullRequestId?: number;
  title?: string;
  status?: string;
  isDraft?: boolean;
  targetRefName?: string;
  repository?: { id?: string; project?: { id?: string } };
  autoCompleteSetBy?: { id?: string };
  completionOptions?: CompletionOptions;
};

type FoundPullRequest = PullRequest & { title: string; repository: { id: string; project: { id: string } } };

export type AutoComplete = {
  autoCompleteSetBy: { id: string };
  completionOptions: Required<CompletionOptions>;
};

// What the command needs from Azure DevOps, so the tests can stand in for it
export type Client = {
  pullRequest(number: number): Promise<PullRequest | undefined>;
  setAutoComplete(number: number, pullRequest: FoundPullRequest, autoComplete: AutoComplete): Promise<void>;
  signedInUser(): Promise<string>;
};

const USAGE = "Usage: node tools/auto-complete/set-auto-complete.ts <PR number> [<PR number> ...], with each PR's number a positive whole number.";

export function pullRequestNumbers(args: string[]): number[] {
  if (args.length === 0) {
    throw new Stop(USAGE);
  }
  return args.map((arg) => {
    if (!/^[1-9][0-9]*$/.test(arg) || !Number.isSafeInteger(Number(arg))) {
      throw new Stop(USAGE);
    }
    return Number(arg);
  });
}

// The organization's address, from SYSTEM_COLLECTIONURI, which Azure Pipelines sets from a run, or
// from AZDO_ORG_SERVICE_URL, which the dev container builds from AZDO_ORG on the dev VM, so no file
// names it (docs/adr/0022-the-azure-devops-organization-comes-from-where-each-tool-runs.md)
export function organizationAddress(env: Record<string, string | undefined>): string {
  const variable = env.SYSTEM_COLLECTIONURI?.trim() ? "SYSTEM_COLLECTIONURI" : "AZDO_ORG_SERVICE_URL";
  const address = env[variable]?.trim() ?? "";
  const unset = new Stop(
    "Neither SYSTEM_COLLECTIONURI nor AZDO_ORG_SERVICE_URL holds the Azure DevOps organization's address. Set AZDO_ORG on the dev VM to the organization's name, then rebuild the dev container.",
  );
  if (!address) {
    throw unset;
  }

  // The command sends its bearer token to this address, so it goes only to Azure DevOps' own host
  // over https, and the message never prints an address that isn't one
  const elsewhere = new Stop(`${variable} isn't https://dev.azure.com/ followed by an organization's name, so the command won't send its token there.`);
  const url = URL.canParse(address) ? new URL(address) : undefined;
  if (!url || url.protocol !== "https:" || url.host !== "dev.azure.com" || url.username || url.password || url.search || url.hash) {
    throw elsewhere;
  }
  const segments = url.pathname.split("/").filter(Boolean);
  if (segments.length === 0) {
    throw unset; // what AZDO_ORG_SERVICE_URL holds when AZDO_ORG is empty on the dev VM
  }
  if (segments.length > 1) {
    throw elsewhere;
  }
  return `${url.origin}/${segments[0]}`;
}

export function mergeMessage(number: number, title: string): string {
  return `Merged PR ${number}: ${title}`;
}

function isFound(pullRequest: PullRequest | undefined): pullRequest is FoundPullRequest {
  return typeof pullRequest?.title === "string" && !!pullRequest.repository?.id && !!pullRequest.repository.project?.id;
}

// Why the command won't set a PR's auto-complete, or undefined if it will
export function refusal(number: number, pullRequest: PullRequest | undefined): string | undefined {
  if (!isFound(pullRequest)) {
    return `PR ${number} wasn't found in the organization.`;
  }
  if (pullRequest.status !== "active") {
    return `PR ${number} isn't active.`;
  }
  if (pullRequest.isDraft) {
    return `PR ${number} is a draft.`;
  }
  if (pullRequest.targetRefName !== MAIN) {
    return `PR ${number} doesn't target main.`;
  }
  return undefined;
}

// The PATCH's whole body, so it changes nothing on the PR but its auto-complete
export function autoComplete(userId: string, number: number, title: string): AutoComplete {
  return {
    autoCompleteSetBy: { id: userId },
    completionOptions: {
      mergeStrategy: "squash",
      mergeCommitMessage: mergeMessage(number, title),
      deleteSourceBranch: true,
      transitionWorkItems: false,
      bypassPolicy: false,
    },
  };
}

// The names of the options that the PR, read back, doesn't hold as set. Names only, since a value
// such as the message can hold names.
export function differences(expected: AutoComplete, actual: PullRequest): string[] {
  const options = actual.completionOptions ?? {};
  const differing: string[] = [];
  if (actual.autoCompleteSetBy?.id !== expected.autoCompleteSetBy.id) {
    differing.push("autoCompleteSetBy");
  }
  if (options.mergeStrategy !== expected.completionOptions.mergeStrategy) {
    differing.push("mergeStrategy");
  }
  if (options.mergeCommitMessage !== expected.completionOptions.mergeCommitMessage) {
    differing.push("mergeCommitMessage");
  }
  if (options.deleteSourceBranch !== true) {
    differing.push("deleteSourceBranch");
  }
  if (options.transitionWorkItems === true) {
    differing.push("transitionWorkItems");
  }
  if (options.bypassPolicy === true) {
    differing.push("bypassPolicy");
  }
  return differing;
}

// Checks every PR first and changes nothing if any is refused. Then sets each one's auto-complete
// and reads it back. An error while setting one PR is printed and the command goes on to the next,
// rather than stopping at the first, so each PR's outcome is printed. Returns whether every PR's
// auto-complete took, so an error makes the command fail at the end.
export async function setAutoComplete(numbers: number[], client: Client, print: (line: string) => void): Promise<boolean> {
  const found: [number, FoundPullRequest][] = [];
  const refusals: string[] = [];
  for (const number of numbers) {
    const pullRequest = await client.pullRequest(number);
    const reason = refusal(number, pullRequest);
    if (reason) {
      refusals.push(reason);
    } else if (isFound(pullRequest)) {
      found.push([number, pullRequest]);
    }
  }
  if (refusals.length > 0) {
    refusals.forEach((reason) => print(reason));
    print("Nothing was changed on any PR.");
    return false;
  }

  const userId = await client.signedInUser();
  let allSet = true;
  for (const [number, pullRequest] of found) {
    const expected = autoComplete(userId, number, pullRequest.title);
    try {
      await client.setAutoComplete(number, pullRequest, expected);
      const readBack = await client.pullRequest(number);
      const differing = readBack ? differences(expected, readBack) : undefined;
      if (!differing) {
        print(`PR ${number} wasn't found when read back.`);
        allSet = false;
      } else if (differing.length === 0) {
        print(`${number} set`);
      } else {
        print(`${number} differs in ${differing.join(", ")}`);
        allSet = false;
      }
    } catch (error) {
      if (!(error instanceof Stop)) {
        throw error;
      }
      print(error.message);
      allSet = false;
    }
  }
  return allSet;
}

function entraToken(): string {
  let token = "";
  try {
    // az comes from PATH. A person runs this in the dev container, whose PATH comes from its image,
    // where anything that could put another az ahead of it could already run code as that person.
    // Its stderr is kept, since the Azure CLI's errors can name the account.
    token = execFileSync("az", ["account", "get-access-token", "--resource", AZURE_DEVOPS, "--query", "accessToken", "--output", "tsv"], {
      encoding: "utf8",
      stdio: ["ignore", "pipe", "pipe"],
    }).trim();
  } catch {
    // token stays empty
  }
  if (!token) {
    throw new Stop("The Azure CLI couldn't get a token for Azure DevOps. Sign in with az login, then run the command again.");
  }
  return token;
}

// Its messages never hold a request's path, which holds IDs, its address or a response's body
function azureDevOps(organization: string, token: string): Client {
  async function call(path: string, about: string, method = "GET", body?: unknown): Promise<Response> {
    try {
      return await fetch(`${organization}/${path}`, {
        method,
        redirect: "error", // the token goes to the organization's address and nowhere else
        headers: { Authorization: `Bearer ${token}`, Accept: "application/json", "Content-Type": "application/json" },
        body: body === undefined ? undefined : JSON.stringify(body),
      });
    } catch {
      throw new Stop(`The command couldn't reach Azure DevOps ${about}.`);
    }
  }

  async function json<T>(response: Response, about: string): Promise<T> {
    if (!response.ok) {
      throw new Stop(`Azure DevOps answered ${response.status} ${about}.`);
    }
    try {
      return (await response.json()) as T;
    } catch {
      throw new Stop(`Azure DevOps didn't answer with JSON ${about}.`);
    }
  }

  return {
    async pullRequest(number) {
      const about = `for PR ${number}`;
      // The organization's route finds the PR in any project and repo, and returns their IDs
      const response = await call(`_apis/git/pullrequests/${number}?${API_VERSION}`, about);
      return response.status === 404 ? undefined : json<PullRequest>(response, about);
    },
    async setAutoComplete(number, pullRequest, body) {
      const about = `when setting PR ${number}'s auto-complete`;
      const project = encodeURIComponent(pullRequest.repository.project.id);
      const repository = encodeURIComponent(pullRequest.repository.id);
      await json(await call(`${project}/_apis/git/repositories/${repository}/pullrequests/${number}?${API_VERSION}`, about, "PATCH", body), about);
    },
    async signedInUser() {
      const about = "when asked who the Azure CLI is signed in as";
      const data = await json<{ authenticatedUser?: { id?: string } }>(await call("_apis/connectionData", about), about);
      if (!data.authenticatedUser?.id) {
        throw new Stop("Azure DevOps didn't say who the Azure CLI is signed in as.");
      }
      return data.authenticatedUser.id;
    },
  };
}

if (import.meta.main) {
  try {
    const numbers = pullRequestNumbers(process.argv.slice(2));
    const client = azureDevOps(organizationAddress(process.env), entraToken());
    if (!(await setAutoComplete(numbers, client, (line) => console.log(line)))) {
      process.exitCode = 1;
    }
  } catch (error) {
    if (!(error instanceof Stop)) {
      throw error;
    }
    console.error(error.message);
    process.exitCode = 1;
  }
}
