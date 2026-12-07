# Build log: collaborative conversations

What was built, task by task, and how it was checked.

## 2026-12-07

### T1: Domain and storage

- `Collaborative = 2` share mode. `SenderUserKey` on messages, `AddedByUserKey` on resources,
  `ContextAddedBy` on chats and projects. New `AIProjectShare` and its table.
- `ContextIds` column renamed to `Contexts` (rename, not drop/add, in both migrations) and widened
  to `nvarchar(max)` on SQL Server. It now holds `[{"id","addedBy"}]`; the old plain-id array still
  reads (`AttachedContextsJson`).
- Run lock columns `ActiveRunUserKey` and `ActiveRunHeartbeatAt` on the chat table (used by T7).
- Known gap until T3: an update maps the request to a fresh object, so attribution is not yet kept
  across updates.
- Checked: `CollaborationStorageTests` (round trip, old form, 120 contexts, resource and message
  attribution). Workspace solution: unit 221 passed / 3 skipped, integration 12 passed.
  `dotnet format --verify-no-changes` clean on changed files.
