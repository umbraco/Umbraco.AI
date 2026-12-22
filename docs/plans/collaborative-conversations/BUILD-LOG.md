# Build log

Demo site: https://127.0.0.1:44301 · start: `cd demos/v18/Umbraco.AI.DemoSite && dotnet run --launch-profile DemoSite` · log: `/private/tmp/claude-501/s/573560283396/scratchpad/demo-site.log`

PR: https://github.com/umbraco/Umbraco.AI/pull/854 (draft, push after each finished task)

## Carried forward from reviews

- **From T1, for T8:** fix the code comments that still say "Snapshot or Live" only.
- **From T1, for the PR:** undoing the migration on SQL Server cuts context lists longer than 4000 characters.
- **From T2, for T5 or T9:** the project delete guard counts only the caller's own chats, so other members' chats would lose their project.
- **From T2, for T8:** `GET /conversations/{id}` is still 404 for other users' chats that the list returns, and rows have no `access` yet; make `AIConversationShareReadService.ApplyCutoff` fail closed on an unknown `ScopeMode` with no cutoff.
- **From T2, for T10:** the stream loads project context through the owner-only `GetProjectAsync`, so a member's run would get none; and the member check costs more than the one extra query SPEC allows.
- **From T2, for T23:** `Viewer` does not tell Live from Snapshot (memory read needs Live); until T23 a Collaborator sees held memory text as hidden.
- **From T3 and T4, for T5 and T7:** project share revoke, leave, stop and transfer must lock the
  project row first. Project attachment saves don't re-check membership inside the transaction yet
  (`IsProjectCollaboratorAsync` is ready). Code that needs both rows locks the conversation, then
  the project; `EFCoreAIProjectRepository.DeleteAsync` would go the other way if its set-null rule
  ever fired.
- **From T3, for T8 and T9:** map `AIAttachmentForbiddenException` to 403; it derives from `InvalidOperationException`, so catch it before the catch that answers 404.
- **From T3, for T10 (needs a decision):** attachments are access-checked only when a non-owner adds them. An owner (a member too, on their own chat in a shared project) can attach content they can't browse, and it resolves in a collaborator's run with the collaborator's rights. The same holds for a member who loses access after attaching.
- **From T3, for T16 and T19:** a member's save must send other people's resources back unchanged (position aside), and a new resource a member adds comes back with a new id, so reload from the response.
- **From T3, for T5 and T7:** CI never runs `SqlServerAttachmentLockTests` or
  `SqlServerOwnershipLockTests` (opt-in). Set `UMBRACO_AI_TEST_SQLSERVER` and run them by hand when
  these repositories change.
- **From T4, for T6 (required before T8):** `AddMessagesAsync` must call `LockConversationAsync`
  first (possible SQL Server deadlock with a hand-over, not reproduced), and no user message may be
  saved with a null sender, including from a run in flight during a hand-over.
- **From T4, for T8:** map `AIConversationOwnerCannotLeaveException` and
  `AIConversationNewOwnerInvalidException` to 400, before the catch that answers 404. Truncate
  checks the owner only before its transaction, so re-check inside it. Transfer doesn't check the
  new owner is still a usable user.
- **From T4, for T10 (check):** run session state is per conversation, so remembered tool
  approvals might carry over to other members and to a new owner.
- **From T4, for T13 and T14:** changing a Collaborator to Viewer publishes no notification, so
  decide how their queued messages and hub features are dropped.
- **From T4, for T22:** Collaborative shares send today's email, which says the recipient can't
  send messages.

## Tasks

- **Baseline** (22-12-2026, after merging `v18/dev`): Workspace solution builds with 0 errors; 269 unit tests (3 skipped) and 11 integration tests pass; all frontends build.
- **T1** `70e0c46f2` Workspace solution build 0 errors; unit 285 passed, 3 skipped; integration 18 passed; format and pre-review checks clean; review PASS in 1 round; demo site smoke PASS through the Management API on SQLite (migration applied, old-form chat contexts read and saved, new project and chat with contexts saved and re-read; old-form project row not checked live, covered by integration test only; UI not driven). SQL Server: migration generated; its SQL scripts were applied up and down on a throwaway SQL Server 2022 container by the reviewer, but no site or repository run on SQL Server.
- **T2** `33f450b12` Workspace solution build 0 errors; unit 340 passed, 3 skipped; integration 32 passed; format and pre-review checks clean; review PASS in 2 rounds (round 1: format only); demo site smoke PASS through the Management API on SQLite (member reads messages of a Collaborative share, 404 before sharing, on a Live share and after revoke; writes and GET by id refused; project owner lists and reads a member's chat). Not run: shared-project access live (no sharing endpoint until a later task), a non-admin member, SQL Server, UI.
- **T3** `0665ce920` Workspace solution build 0 errors; unit 415 passed, 3 skipped; integration 36 passed, 8 skipped (the opt-in SQL Server lock tests, which passed 8/8 on a throwaway SQL Server 2022 container, run by builder and reviewer); format clean; pre-review checks: one test-skip finding kept and accepted by the reviewer; review PASS in 2 rounds (round 1: SQL Server race, unreadable settings); demo site smoke PASS through the Management API on SQLite (attribution stored and not forgeable, old rows re-save, projectId rule on create and update, non-owner PUT 404). Not exercised live: the member attachment methods and the access guard (no route until T8/T9), a Collaborator on a shared project, the UI.
- **T4** `3e5955939` Workspace solution build 0 errors; unit 444 passed, 3 skipped; integration 61 passed, 22 skipped (opt-in SQL Server lock tests, which passed 22/22 on a throwaway SQL Server 2022 container, run by builder and reviewer; no persistence change after that run); format: only pre-existing using-block blank lines in untouched lines; pre-review checks: one test-skip finding kept and accepted by the reviewer; review PASS in 2 rounds (round 1: post-commit notification lost on client disconnect); demo site smoke PASS through the Management API on SQLite (Collaborative share, member reads, role change in place, unknown user 400, non-owner 404, revoke, re-share, owner PUT and delete). Not exercised live: leave, stop sharing and hand over (no endpoint until T8), message content and a successful Snapshot share (chat had no messages), SQL Server, UI.
