# Build log

Demo site: https://127.0.0.1:44301 · start: `cd demos/v18/Umbraco.AI.DemoSite && dotnet run --launch-profile DemoSite` · log: `/private/tmp/claude-501/s/573560283396/scratchpad/demo-site.log`

PR: https://github.com/umbraco/Umbraco.AI/pull/854 (draft, push after each finished task)

## Carried forward from reviews

- **From T1, for T3:** test an update that carries a contributor through to storage.
- **From T1, for T8:** fix the code comments that still say "Snapshot or Live" only.
- **From T1, for the PR:** undoing the migration on SQL Server cuts context lists longer than 4000 characters.
- **From T2, for T3 (must land before T5):** setting or changing a chat's `ProjectId` needs Collaborator access or better on that project; an unchanged `ProjectId` must still save. Today any project id is accepted, which puts the chat in that project's lists.
- **From T2, for T3:** if member attachment updates publish the conversation saving notification, check the agent saving handler, which reads owner-only.
- **From T2, for T4 (and T23):** the owner's read skips held-memory redaction, so after a transfer the new owner could read the old owner's held memory text. Decide and test.
- **From T2, for T5 or T9:** the project delete guard counts only the caller's own chats, so other members' chats would lose their project.
- **From T2, for T8:** `GET /conversations/{id}` is still 404 for other users' chats that the list returns, and rows have no `access` yet; make `AIConversationShareReadService.ApplyCutoff` fail closed on an unknown `ScopeMode` with no cutoff.
- **From T2, for T10:** the stream loads project context through the owner-only `GetProjectAsync`, so a member's run would get none; and the member check costs more than the one extra query SPEC allows.
- **From T2, for T23:** `Viewer` does not tell Live from Snapshot (memory read needs Live); until T23 a Collaborator sees held memory text as hidden.

## Tasks

- **Baseline** (22-12-2026, after merging `v18/dev`): Workspace solution builds with 0 errors; 269 unit tests (3 skipped) and 11 integration tests pass; all frontends build.
- **T1** `70e0c46f2` Workspace solution build 0 errors; unit 285 passed, 3 skipped; integration 18 passed; format and pre-review checks clean; review PASS in 1 round; demo site smoke PASS through the Management API on SQLite (migration applied, old-form chat contexts read and saved, new project and chat with contexts saved and re-read; old-form project row not checked live, covered by integration test only; UI not driven). SQL Server: migration generated; its SQL scripts were applied up and down on a throwaway SQL Server 2022 container by the reviewer, but no site or repository run on SQL Server.
- **T2** `33f450b12` Workspace solution build 0 errors; unit 340 passed, 3 skipped; integration 32 passed; format and pre-review checks clean; review PASS in 2 rounds (round 1: format only); demo site smoke PASS through the Management API on SQLite (member reads messages of a Collaborative share, 404 before sharing, on a Live share and after revoke; writes and GET by id refused; project owner lists and reads a member's chat). Not run: shared-project access live (no sharing endpoint until a later task), a non-admin member, SQL Server, UI.
