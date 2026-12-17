import assert from "node:assert/strict";
import { test } from "node:test";
import { areaPathOf, inAreas, printable, refusal } from "./guard.ts";
import type { WorkItemRef } from "./guard.ts";

const story: WorkItemRef = { id: "61", branchPrefix: "story" };

const pullRequest = {
  action: "create",
  sourceRefName: "refs/heads/story/61-trim-role",
  targetRefName: "refs/heads/main",
  workItems: "61",
};

test("allows pushing the item's own branch", () => {
  assert.equal(refusal("Bash", { command: "git push -u origin story/61-trim-role" }, story), undefined);
  assert.equal(refusal("Bash", { command: "git add -A && git commit -m \"Trim the role #61\" && git push origin story/61-trim-role" }, story), undefined);
});

test("refuses any other push", () => {
  for (const command of [
    "git push origin main",
    "git push origin story/61-trim-role:main",
    "git push origin HEAD:refs/heads/main",
    "git push --force origin story/61-trim-role",
    "git push -u origin story/61-trim-role --force",
    "git push origin --delete story/61-trim-role",
    "git push origin story/62-other-story",
    "git push origin bug/61-trim-role",
    "git push",
    "git -C . push origin main",
    "git status && git push origin main",
  ]) {
    assert.ok(refusal("Bash", { command }, story), command);
  }
});

test("leaves other commands to the allowed-tools list", () => {
  assert.equal(refusal("Bash", { command: "dotnet test --solution GroundWerk.slnx" }, story), undefined);
  assert.equal(refusal("Bash", { command: "git commit -m \"Push the trim into the parser #61\"" }, story), undefined);
  assert.equal(refusal("Bash", { command: "git commit -m \"push the trim into the parser #61\"" }, story), undefined);
  assert.equal(refusal("Read", { file_path: "AGENTS.md" }, story), undefined);
});

test("allows creating the item's PR", () => {
  assert.equal(refusal("mcp__ado__repo_pull_request_write", pullRequest, story), undefined);
});

test("refuses votes, reviewers, auto-complete and other PRs", () => {
  for (const args of [
    { action: "vote", vote: "Approved", pullRequestId: 7 },
    { action: "update", autoComplete: true, pullRequestId: 7 },
    { action: "update", status: "Abandoned", pullRequestId: 7 },
    { action: "update_reviewers", reviewerAction: "add", pullRequestId: 7 },
    { action: "update_reviewers", reviewerAction: "remove", pullRequestId: 7 },
    { ...pullRequest, sourceRefName: "refs/heads/story/62-other-story" },
    { ...pullRequest, targetRefName: "refs/heads/release" },
    { ...pullRequest, workItems: "62" },
    { ...pullRequest, forkSourceRepositoryId: "elsewhere" },
  ]) {
    assert.ok(refusal("mcp__ado__repo_pull_request_write", args, story), JSON.stringify(args));
  }
});

test("allows reading work items", () => {
  assert.equal(refusal("mcp__ado__wit_work_item", { action: "get", id: 61, project: "Project" }, story), undefined);
  assert.equal(refusal("mcp__ado__wit_work_item", { action: "list_comments", workItemId: 61 }, story), undefined);
});

test("refuses any work item action that isn't a read", () => {
  for (const args of [{ action: "update", id: 62 }, { action: "add_child", parentId: 62 }, { action: "GET", id: 62 }, {}]) {
    assert.ok(refusal("mcp__ado__wit_work_item", args, story), JSON.stringify(args));
  }
});

test("allows an item in a listed area or under one", () => {
  assert.equal(inAreas("Project\\AI", "Project", ["AI"]), true);
  assert.equal(inAreas("project\\ai", "Project", ["AI"]), true);
  assert.equal(inAreas("Project\\AI\\Agents", "Project", ["AI"]), true);
  assert.equal(inAreas("Project\\Platform", "Project", ["AI", "Platform"]), true);
});

test("refuses an item outside the listed areas", () => {
  for (const areaPath of ["Project", "Project\\Platform", "Project\\AIX", "Project\\AIX\\Agents", "Other\\AI", "AI"]) {
    assert.equal(inAreas(areaPath, "Project", ["AI"]), false, areaPath);
  }
});

test("writes a listed area as a work item's area path", () => {
  assert.equal(areaPathOf("Platform/AI Developer", "GroundWerk"), "GroundWerk\\Platform\\AI Developer");
});

test("allows an item in a team's AI Developer sub-area or under one", () => {
  const areas = ["Domain/AI Developer", "Platform/AI Developer"];
  assert.equal(inAreas("GroundWerk\\Platform\\AI Developer", "GroundWerk", areas), true);
  assert.equal(inAreas("GroundWerk\\Platform\\AI Developer\\Agents", "GroundWerk", areas), true);
  assert.equal(inAreas("groundwerk\\domain\\ai developer", "GroundWerk", areas), true);
});

test("refuses an item outside the teams' AI Developer sub-areas", () => {
  const areas = ["Domain/AI Developer", "Platform/AI Developer"];
  for (const areaPath of [
    "GroundWerk\\AI",
    "GroundWerk\\Platform",
    "GroundWerk\\Platform\\AI Developers",
    "GroundWerk\\AI\\AI Developer",
    "GroundWerk",
  ]) {
    assert.equal(inAreas(areaPath, "GroundWerk", areas), false, areaPath);
  }
});

test("makes the agent's text inert in the pipeline's log", () => {
  // Built here rather than written out, so no line of this file is a logging command
  const command = `${"#".repeat(2)}vso[task.setvariable variable=GUARD_TEST]changed`;
  for (const text of [
    command,
    `see ${command}`,
    `#${command}`,
    `##${command}`,
    `one\n${command}`,
    `one\r${command}`,
    command.toUpperCase(),
  ]) {
    const lines = printable(text).split("\n");
    assert.ok(lines.every((line) => !/##vso/i.test(line)), "a logging command was left in");
    assert.ok(lines.slice(1).every((line) => line.startsWith("  ")), "a line wasn't indented");
  }
  assert.equal(printable("one\r\ntwo\rthree\nfour"), "one\n  two\n  three\n  four");
});
