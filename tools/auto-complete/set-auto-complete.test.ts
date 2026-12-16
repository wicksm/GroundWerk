import assert from "node:assert/strict";
import { test } from "node:test";
import { autoComplete, differences, mergeMessage, organizationAddress, pullRequestNumbers, refusal, setAutoComplete, Stop } from "./set-auto-complete.ts";
import type { AutoComplete, Client, PullRequest } from "./set-auto-complete.ts";

const ready: PullRequest = {
  pullRequestId: 54,
  title: "Story 61: Remove the pipeline's old file and moved blocks",
  status: "active",
  isDraft: false,
  targetRefName: "refs/heads/main",
  repository: { id: "repository", project: { id: "project" } },
};

const unsetMessage = /Set AZDO_ORG on the dev VM/;

test("makes the message from the PR's number and its title as it is", () => {
  assert.equal(mergeMessage(54, ready.title ?? ""), "Merged PR 54: Story 61: Remove the pipeline's old file and moved blocks");
});

test("keeps a title's double quote and backslash in the message and the request's body", () => {
  const title = 'Update dependency "Some.Package" to C:\\tools\\2.0';
  assert.equal(mergeMessage(7, title), 'Merged PR 7: Update dependency "Some.Package" to C:\\tools\\2.0');
  const body = JSON.parse(JSON.stringify(autoComplete("user", 7, title))) as AutoComplete;
  assert.equal(body.completionOptions.mergeCommitMessage, `Merged PR 7: ${title}`);
});

test("sets only auto-complete, as a squash merge that deletes the branch and leaves work items and policies", () => {
  assert.deepEqual(autoComplete("user", 54, "Title"), {
    autoCompleteSetBy: { id: "user" },
    completionOptions: {
      mergeStrategy: "squash",
      mergeCommitMessage: "Merged PR 54: Title",
      deleteSourceBranch: true,
      transitionWorkItems: false,
      bypassPolicy: false,
    },
  });
});

test("takes one or more PR numbers", () => {
  assert.deepEqual(pullRequestNumbers(["54"]), [54]);
  assert.deepEqual(pullRequestNumbers(["54", "126"]), [54, 126]);
});

test("stops with its usage on anything but PR numbers", () => {
  for (const args of [[], ["0"], ["-5"], ["5.0"], ["054"], ["abc"], ["54", "x"], ["99999999999999999999"]]) {
    assert.throws(() => pullRequestNumbers(args), (error: unknown) => error instanceof Stop && /^Usage:/.test(error.message), args.join(" "));
  }
});

test("allows an active PR into main that isn't a draft", () => {
  assert.equal(refusal(54, ready), undefined);
});

test("refuses a PR it can't find", () => {
  assert.equal(refusal(54, undefined), "PR 54 wasn't found in the organization.");
  assert.equal(refusal(54, { ...ready, repository: undefined }), "PR 54 wasn't found in the organization.");
  assert.equal(refusal(54, { ...ready, repository: { id: "repository" } }), "PR 54 wasn't found in the organization.");
});

test("refuses a PR that isn't active", () => {
  assert.equal(refusal(54, { ...ready, status: "completed" }), "PR 54 isn't active.");
  assert.equal(refusal(54, { ...ready, status: "abandoned" }), "PR 54 isn't active.");
});

test("refuses a draft", () => {
  assert.equal(refusal(54, { ...ready, isDraft: true }), "PR 54 is a draft.");
});

test("refuses a PR that doesn't target main", () => {
  assert.equal(refusal(54, { ...ready, targetRefName: "refs/heads/release" }), "PR 54 doesn't target main.");
  assert.equal(refusal(54, { ...ready, targetRefName: "refs/heads/main-old" }), "PR 54 doesn't target main.");
});

test("takes the organization's address from SYSTEM_COLLECTIONURI first, without its trailing slash", () => {
  assert.equal(organizationAddress({ SYSTEM_COLLECTIONURI: "https://dev.azure.com/example-org/" }), "https://dev.azure.com/example-org");
  assert.equal(
    organizationAddress({ SYSTEM_COLLECTIONURI: "https://dev.azure.com/example-org/", AZDO_ORG_SERVICE_URL: "https://dev.azure.com/other-org" }),
    "https://dev.azure.com/example-org",
  );
});

test("takes the organization's address from AZDO_ORG_SERVICE_URL when SYSTEM_COLLECTIONURI isn't set", () => {
  assert.equal(organizationAddress({ AZDO_ORG_SERVICE_URL: "https://dev.azure.com/example-org" }), "https://dev.azure.com/example-org");
  assert.equal(organizationAddress({ SYSTEM_COLLECTIONURI: " ", AZDO_ORG_SERVICE_URL: "https://dev.azure.com/example-org" }), "https://dev.azure.com/example-org");
});

test("says to set AZDO_ORG on the dev VM when neither variable names an organization", () => {
  for (const env of [
    {},
    { SYSTEM_COLLECTIONURI: "", AZDO_ORG_SERVICE_URL: "" },
    { AZDO_ORG_SERVICE_URL: "https://dev.azure.com/" },
    { AZDO_ORG_SERVICE_URL: "https://dev.azure.com" },
    { SYSTEM_COLLECTIONURI: "https://dev.azure.com//" },
  ]) {
    assert.throws(() => organizationAddress(env), (error: unknown) => error instanceof Stop && unsetMessage.test(error.message), JSON.stringify(env));
  }
});

test("won't send its token to an address that isn't Azure DevOps' own, and doesn't print it", () => {
  for (const address of [
    "http://dev.azure.com/example-org",
    "https://elsewhere.example/example-org",
    "https://dev.azure.com.elsewhere.example/example-org",
    "https://dev.azure.com:8443/example-org",
    "https://user@dev.azure.com/example-org",
    "https://dev.azure.com/example-org/example-project",
    "https://dev.azure.com/example-org?x=1",
    "dev.azure.com/example-org",
    "not an address",
  ]) {
    for (const variable of ["SYSTEM_COLLECTIONURI", "AZDO_ORG_SERVICE_URL"]) {
      assert.throws(
        () => organizationAddress({ [variable]: address }),
        (error: unknown) =>
          error instanceof Stop &&
          error.message.startsWith(`${variable} isn't https://dev.azure.com/ followed by an organization's name`) &&
          !error.message.includes("example-org") &&
          !error.message.includes(address),
        `${variable}=${address}`,
      );
    }
  }
});

const expected = autoComplete("user", 54, "Title");
const setAsExpected: PullRequest = { ...ready, autoCompleteSetBy: { id: "user" }, completionOptions: { ...expected.completionOptions } };

test("finds no difference when the PR holds every option as set", () => {
  assert.deepEqual(differences(expected, setAsExpected), []);
  const { transitionWorkItems: _transition, bypassPolicy: _bypass, ...withoutFalseOptions } = expected.completionOptions;
  assert.deepEqual(differences(expected, { ...setAsExpected, completionOptions: withoutFalseOptions }), []);
});

test("names each option the PR doesn't hold as set", () => {
  const options = expected.completionOptions;
  const cases: [PullRequest, string][] = [
    [{ ...setAsExpected, autoCompleteSetBy: { id: "someone else" } }, "autoCompleteSetBy"],
    [{ ...setAsExpected, autoCompleteSetBy: undefined }, "autoCompleteSetBy"],
    [{ ...setAsExpected, completionOptions: { ...options, mergeStrategy: "noFastForward" } }, "mergeStrategy"],
    [{ ...setAsExpected, completionOptions: { ...options, mergeCommitMessage: "Title" } }, "mergeCommitMessage"],
    [{ ...setAsExpected, completionOptions: { ...options, deleteSourceBranch: false } }, "deleteSourceBranch"],
    [{ ...setAsExpected, completionOptions: { ...options, transitionWorkItems: true } }, "transitionWorkItems"],
    [{ ...setAsExpected, completionOptions: { ...options, bypassPolicy: true } }, "bypassPolicy"],
  ];
  for (const [actual, option] of cases) {
    assert.deepEqual(differences(expected, actual), [option], option);
  }
  assert.deepEqual(differences(expected, { ...ready }), ["autoCompleteSetBy", "mergeStrategy", "mergeCommitMessage", "deleteSourceBranch"]);
});

// Stands in for Azure DevOps: holds PRs by number and records each auto-complete set
function fakeClient(pullRequests: Map<number, PullRequest>, holds: (body: AutoComplete) => PullRequest["completionOptions"] = (body) => body.completionOptions) {
  const set: [number, AutoComplete][] = [];
  const client: Client = {
    pullRequest: async (number) => pullRequests.get(number),
    setAutoComplete: async (number, pullRequest, body) => {
      set.push([number, body]);
      pullRequests.set(number, { ...pullRequest, autoCompleteSetBy: body.autoCompleteSetBy, completionOptions: holds(body) });
    },
    signedInUser: async () => "user",
  };
  return { client, set };
}

test("sets each PR's auto-complete and prints its number and set", async () => {
  const { client, set } = fakeClient(new Map([[54, { ...ready }], [55, { ...ready, pullRequestId: 55, title: 'Say "hi" \\ there' }]]));
  const lines: string[] = [];
  assert.equal(await setAutoComplete([54, 55], client, (line) => lines.push(line)), true);
  assert.deepEqual(lines, ["54 set", "55 set"]);
  assert.deepEqual(set, [
    [54, autoComplete("user", 54, ready.title ?? "")],
    [55, autoComplete("user", 55, 'Say "hi" \\ there')],
  ]);
});

test("changes nothing on any PR when one is refused, and prints each refusal", async () => {
  const { client, set } = fakeClient(new Map([[54, { ...ready }], [55, { ...ready, isDraft: true }], [56, { ...ready, status: "completed" }]]));
  const lines: string[] = [];
  assert.equal(await setAutoComplete([54, 55, 56, 57], client, (line) => lines.push(line)), false);
  assert.deepEqual(lines, ["PR 55 is a draft.", "PR 56 isn't active.", "PR 57 wasn't found in the organization.", "Nothing was changed on any PR."]);
  assert.deepEqual(set, []);
});

test("prints which option differs when the read-back doesn't match, and fails", async () => {
  const { client } = fakeClient(new Map([[54, { ...ready }]]), (body) => ({ ...body.completionOptions, deleteSourceBranch: false }));
  const lines: string[] = [];
  assert.equal(await setAutoComplete([54], client, (line) => lines.push(line)), false);
  assert.deepEqual(lines, ["54 differs in deleteSourceBranch"]);
});

test("prints a PR's error and goes on to the next", async () => {
  const { client, set } = fakeClient(new Map([[54, { ...ready }], [55, { ...ready, pullRequestId: 55 }]]));
  const setOne = client.setAutoComplete;
  client.setAutoComplete = async (number, pullRequest, body) => {
    if (number === 54) {
      throw new Stop("Azure DevOps answered 403 when setting PR 54's auto-complete.");
    }
    await setOne(number, pullRequest, body);
  };
  const lines: string[] = [];
  assert.equal(await setAutoComplete([54, 55], client, (line) => lines.push(line)), false);
  assert.deepEqual(lines, ["Azure DevOps answered 403 when setting PR 54's auto-complete.", "55 set"]);
  assert.deepEqual(set.map(([number]) => number), [55]);
});
