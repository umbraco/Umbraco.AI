# Report a refused rollback as 400, not 404

Branch `v18/topic/rollback-validation-400`, cut from `v18/dev`. Source: tracker issue #923
(follow-up to #906).

## Problem

Rolling a versioned entity back to an earlier version answers 404 "Rollback failed" when the
service refuses the rollback for a validation reason. The backoffice then says the version is
missing, when the real problem is that the old version isn't valid any more. A refused
rollback should answer 400 with the reason. A missing entity or version should still answer
404.

## Repro

1. Have a test whose earlier version holds two graders with the same id (allowed before #906).
2. `POST /umbraco/ai/management/api/v1/versions/test/{id}/{version}/rollback` for that version.
3. Expected: 400 with "duplicate grader id" in the detail. Actual: 404 "Rollback failed".

Unit level: an adapter whose `RollbackAsync` throws `InvalidOperationException` makes
`EntityVersionHistoryController.RollbackToVersion` return 404.

## Cause

- `Umbraco.AI/src/Umbraco.AI.Web/Api/Management/Versioning/Controllers/EntityVersionHistoryController.cs`,
  `RollbackToVersion`: catches every `InvalidOperationException` and returns 404.
- The services and adapters throw `InvalidOperationException` for both "not found"
  (`Rollback*Async` in the Connection, Profile, Context, Guardrail and Test services; the
  Prompt and Agent adapters) and "refused" (save validation, alias clash, save/rollback
  cancelled by a notification, #906's duplicate ids). The controller can't tell them apart.
- Same cause elsewhere: none. Every versioned entity goes through this one endpoint, so one
  fix covers them all.

## Approach

The controller checks the two not-found cases itself before rolling back, with the signals it
already uses for the `GetVersion` endpoint: the adapter's `GetEntityAsync` returning null means
404 "Entity not found", and `IAIEntityVersionService.GetVersionAsync` returning null means 404
"Version not found". After that, an `InvalidOperationException` from `RollbackAsync` can only be
a refusal, so it answers 400 "Rollback refused" with the exception's message. This was picked
over a new "not found" exception type in Core: it needs no public API change, no new Core
floor for Prompt and Agent, and it also covers third-party adapters that throw plain
`InvalidOperationException`. The `RollbackAsync` doc comment on `IAIVersionableEntityAdapter`
is updated to say what the exception now means.

## Tasks

- [x] Check entity and version exist before rollback in `EntityVersionHistoryController` (404),
  map `InvalidOperationException` from `RollbackAsync` to 400, update the
  `IAIVersionableEntityAdapter.RollbackAsync` doc; unit tests for 404 missing entity, 404
  missing version and 400 refused (with the reason in the detail)

## Out of scope

- Changing what the services throw, or adding a new exception type.
- `ArgumentException` from a rollback (still unhandled, as before).
- How the backoffice words the error it shows for a 400.

## Decisions

Choices made during the build that this file left open. Dated, with who decided.

- 21-12-2026: Entity and version existence checked in the controller via adapter GetEntityAsync and version service GetVersionAsync; docs on GetEntityAsync remarks updated to match (change-build, task 1, agent)

## Follow-ups

- Rollback in the Connection, Profile, Context, Guardrail and Test services never checks alias uniqueness, so rolling back to an alias another entity now holds fails at the database with a 500 (seen live on a context). Different cause from this change.

## Log

PR: https://github.com/umbraco/Umbraco.AI/pull/928

Demo site: not started for task 1 (unit-tested controller change); live check at Finish, `git wdp-port` for the port.

- Task 1: `672a7ddb2`. Unit project 3008/3008 pass incl. new RollbackResultTests (404 entity, 404 version, 400 refused, 204); build 0 errors; dotnet format clean; reviewer PASS
- Finish: new controller tests fail 3/11 against the old controller and pass 11/11 after. Live on the demo site (port 44305): test rollback to a version with duplicate grader ids gives 400 "Rollback refused" naming the id; missing version 99 gives 404 "Version not found"; unknown context id gives 404 "Entity not found". Site stopped.
