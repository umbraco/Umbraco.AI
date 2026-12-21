# Reject duplicate grader or variation ids when saving a test

Branch `v18/topic/test-duplicate-grader-ids`, cut from `v18/dev`. Source: tracker issue #906
(follow-up to #887).

## Problem

A test can be saved with two graders, or two variations, that share the same non-empty id.
The save succeeds, but runs and comparisons match results to graders and variations by id, so
their results get mixed up. The save should be rejected with an error that names the duplicate.

## Repro

1. Call `IAITestService.SaveTestAsync` (or `POST`/`PUT` the test Management API endpoint) with
   two graders that have the same `id`.
2. Expected: the save is rejected and the error names the duplicate id.
3. Actual: the save succeeds (`201`/`204` from the API).

## Cause

- `Umbraco.AI/src/Umbraco.AI.Core/Tests/AITestService.cs`: `SaveTestAsync` and
  `RollbackTestAsync` call `AssignMissingChildIds` (fills empty ids, #887) but never check
  that the ids are unique.
- `CreateTestController` / `UpdateTestController` pass the mapped test straight to the
  service, so the API has no check either.
- Same cause elsewhere: none found. Prompts and agents have no child collections looked up by
  id.

## Approach

Add an internal helper in Core that finds the first id used by more than one grader or
variation. The service calls it right after `AssignMissingChildIds` in both save and rollback,
and throws `InvalidOperationException` naming the duplicate, like its other validation. The
two test controllers call the same helper on the mapped test before saving and return a `400`
problem details naming the duplicate, through the existing `TestOperationStatus` pattern. The
controller check is needed because the service's exceptions are not caught there and would
surface as a `500`.

## Tasks

- [x] Core: add the duplicate-id helper, call it in `SaveTestAsync` and `RollbackTestAsync`,
      unit tests for duplicate grader ids, duplicate variation ids, and the rollback path
- [x] Web: `CreateTestController` and `UpdateTestController` return a `400` naming the
      duplicate id (new `TestOperationStatus` value), unit tests for both controllers

## Out of scope

- Catching the service's other `InvalidOperationException`s in the test controllers.
- Cleaning up tests already saved with duplicate ids.
- Any change to the test editor screen (it always sends unique ids).

## Decisions

- 21-12-2026: Rollback duplicate check runs before the RollingBack notification and version save so a rejected rollback has no side effects (change-build, task 1, agent)
- 21-12-2026: Duplicate result exposes AITestChildKind enum + Message for task 2 controllers (change-build, task 1, agent)
- 21-12-2026: Validator ignores Guid.Empty so controllers (which run before ids are filled) do not reject several new graders with empty ids (change-build, task 2, agent)
- 21-12-2026: DuplicateChildIdResult is internal on TestControllerBase because the duplicate type is internal; TestOperationStatusResult left unchanged (change-build, task 2, agent)
- 21-12-2026: Folded in: TestOperationStatusResult gets 400 cases for the two new statuses, so they never fall through to the 500 default (change-build, whole-change review, agent)

## Follow-ups

- Rolling back to a stored version that holds duplicate ids returns a 404 "Rollback failed" with the duplicate message, because the version history controller maps every `InvalidOperationException` to 404. Pre-existing mapping; a 400 would fit validation better.

## Log

PR: https://github.com/umbraco/Umbraco.AI/pull/907

Demo site: none started for the task loop; final check on the v18 worktree demo site (port from `git wdp-port`).

- Task 1: `a66435110`. build ok; 76 AITest unit tests + 2984 full unit suite pass through SaveTestAsync/RollbackTestAsync; dotnet format clean; reviewer PASS
- Task 2: `cb3b830b8`. build ok; 7 new controller tests + 2991 full unit suite pass; dotnet format clean on changed lines (pre-existing using-group blank-line findings at HEAD); reviewer PASS; no live check
- Fold-in: `317766db7`. 400 cases for the new statuses; whole-change review PASS (86/86 AITest + controller tests)
- Live check (v18 demo site, Management API): PUT with duplicate grader id -> 400 naming the id; duplicate variation id -> 400; POST with duplicate grader id -> 400; two new graders with empty ids -> 204; unchanged test -> 204
