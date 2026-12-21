# SQLite writes start with a write

Branch `v18/topic/sqlite-write-first`, cut from `v18/dev`. Source: tracker issue #892.

## Problem

On SQLite, Umbraco AI Search almost never stores a vector. Each write waits 30 seconds and then
fails with `SQLite Error 5: 'database is locked'`, so a rebuild of `UmbAI_Search` indexes next to
nothing and can stop at the reset. Audit log entries now and then stay stuck in "Running" for the
same reason. SQL Server isn't affected.

## Repro

Proven in the issue's "Notes for the fix", on a real WAL SQLite file:

1. Begin a deferred transaction (what the CMS opens on SQLite) and run a SELECT.
2. Commit a write from a second connection.
3. Write from the first transaction.
4. Expected: the write succeeds, or waits its turn. Actual: it retries until the command timeout,
   then fails with `SqliteErrorCode=5`, `SqliteExtendedErrorCode=517` (SQLITE_BUSY_SNAPSHOT).

The guard test does the same through each repository: a test scope that opens a deferred
transaction on a WAL file, and a command interceptor that commits from a second connection right
after the scope's first command.

## Cause

The CMS opens SQLite transactions deferred on purpose
(`SqlitePreferDeferredTransactionsConnection.BeginDbTransaction` calls
`BeginTransaction(isolationLevel, deferred: true)`). EF Core scopes that share the Umbraco
connection use that transaction. A deferred transaction that reads first takes a WAL snapshot;
if another connection commits before it writes, SQLite refuses to make it a writer
(SQLITE_BUSY_SNAPSHOT), and Microsoft.Data.Sqlite retries until the timeout. A write as the first
statement instead takes the write lock and waits for other writers normally. The CMS's own
repositories avoid this by taking a write lock first (`UPDATE umbracoLock`).

Our write scopes read first:

- `Umbraco.AI.Search/src/Umbraco.AI.Search.Db/VectorStore/EFCoreAIVectorStore.cs`: `UpsertAsync`
  (`FirstOrDefaultAsync`, then save), `DeleteAsync`, `DeleteDocumentAsync` and `ResetAsync`
  (`ToListAsync`, then `RemoveRange`). `ResetAsync` loads every vector first, which widens the
  window. Fixed here.
- `Umbraco.AI/src/Umbraco.AI.Persistence/AuditLog/EFCoreAIAuditLogRepository.cs` `SaveAsync`
  (`FindAsync`, then save). Fixed here.
- Same cause: the other EF Core repositories that find and then save, across Core, Agent, Prompt
  and Copilot Workspace (Connections, Profiles, Contexts, Guardrails, Settings, MediaText,
  PersonalContext, Tests, TestRuns, TestTranscripts, UsageStatistics rollups, Agent, Memory,
  Prompt, Conversations, ConversationShares, Projects). Fixed here, same rule. EntityVersions
  already starts every write scope with a write, so it needed no change.

## Approach

Every write scope starts with a write on SQLite. The vector store gets the direct rewrite the
issue suggests: delete, delete-document and reset become one `ExecuteDeleteAsync` each (reset
stops loading every vector), and upsert becomes an `ExecuteUpdateAsync`, then an insert when no
row matched. Everywhere else, a small
internal helper runs a no-op write (a delete that matches no rows) as the scope's first statement
when the provider is SQLite, and the existing find-then-save code stays as it is. A no-op write
takes SQLite's write lock without changing data (checked on a WAL file: the other writer waits,
the first transaction's later write succeeds). This keeps one rule for every repository without
duplicating each entity's column list in an `ExecuteUpdateAsync`, and does nothing on SQL Server.
Each product gets its own internal copy of the helper rather than sharing one from Core, so no
add-on needs a raised Core floor or a co-release for a patch. Write scopes that already start
with a write (an insert, an `ExecuteUpdate`/`ExecuteDelete`) are left alone.

## Tasks

- [x] Core (`Umbraco.AI.Persistence`): add the internal write-first helper and a WAL test harness
  in `Umbraco.AI.Tests.Common` (test scope with a deferred transaction on a WAL file, plus an
  interceptor that commits from a second connection after the scope's first command). Apply the
  helper to `EFCoreAIAuditLogRepository.SaveAsync` and every other Core repository write scope that
  reads before it writes. WAL tests for the audit log `SaveAsync` (insert and update) and at least
  one swept repository; each fails without the fix.
- [x] Search (`Umbraco.AI.Search.Db`): rewrite `UpsertAsync` (delete-then-insert; changed to
  update-first after the whole-branch review), `DeleteAsync`,
  `DeleteDocumentAsync` and `ResetAsync` (single `ExecuteDeleteAsync`). WAL tests for all four in
  `Umbraco.AI.Search.Tests.Unit`, plus behavior tests (upsert replaces, deletes match the right
  rows, reset leaves other indexes alone).
- [x] Agent and Prompt: each product's internal copy of the helper, applied to every write scope
  that reads before it writes (Agent, Memory, Prompt). One WAL test per product.
- [x] Copilot Workspace (`Umbraco.AI.Agent.Conversations.Persistence`): the helper copy, applied
  to Conversations, ConversationShares and Projects write scopes that read first. One WAL test.

## Out of scope

- Changing the CMS's deferred transactions, or a retry on SQLITE_BUSY_SNAPSHOT.
- Scopes nested inside an outer scope that already read before calling a repository. The helper
  makes each repository's own scope safe; a caller that reads in an outer scope first is a
  separate problem.
- Read-only scopes, and write scopes that already start with a write.
- Public API or schema changes; this ships as a patch.
- The `umbracoAIDbDSN` docs note (drafted for UmbracoDocs separately).

## Decisions

Choices made during the build that this file left open. Dated, with who decided.

- 21-12-2026: Audit log `SaveAsync` uses the write-first helper, not `ExecuteUpdateAsync` then
  insert, so its 28-column update isn't kept in two places; same rule, same result
  (issue-resolve, plan, agent)
- 21-12-2026: One internal helper copy per product instead of one shared through
  InternalsVisibleTo from Core, so a patch never forces add-ons to raise their Core floor
  (issue-resolve, plan, agent)

- 21-12-2026: Replacing an existing vector row now gives it a new surrogate Id (delete then insert); nothing reads Id (change-build, task 2, agent). Superseded the same day: upsert is now update-first, then insert, which keeps the Id and avoids a new SQL Server race between two upserts of the same existing row, which the whole-branch review found (change-build, finish, agent)
- 21-12-2026: Search WAL test harness is a Search-local copy of task 1's, not shared from Umbraco.AI.Tests.Common, to keep Search tests off the Core test project (change-build, task 2, agent)
- 21-12-2026: Agent and Prompt WAL harnesses are local copies of task 1's (it is tied to the Core DbContext, migrations assembly and scope), not shared from Tests.Common (change-build, task 3, agent)
- 21-12-2026: WAL test uses SetSessionStateJsonAsync, not AddMessagesAsync, because AddMessagesAsync retries on DbUpdateException and hides the failure as a delay; production turn save shows as a delay, not a hard error (change-build, task 4, agent)
- 21-12-2026: Conversations WAL harness is a local copy of task 3's, holding the context directly instead of wrapping TestEFCoreScope (change-build, task 4, agent)

## Follow-ups

- Callers that read in an outer scope before calling a repository are still exposed on SQLite
  (the repository's helper call is then not the transaction's first statement). Draft issue.
- The WAL test harness exists as five near-identical copies (Core, Search, Agent, Prompt,
  Conversations). A shared test-only package or linked source would keep them in step. Draft issue.
- UmbracoDocs: `umbracoAIDbDSN` moves all Umbraco AI data, not only Search vectors. Draft docs note.
- Two upserts of a brand-new vector chunk at the same moment can still both insert on SQL Server
  and hit the unique index. Same as before this change; not worth a fix unless it's reported.

## Log

PR: https://github.com/umbraco/Umbraco.AI/pull/901
Demo site: not started per task; this change has no screen or endpoint of its own, so each
task's real-entry-point check is its WAL SQLite test, and the demo site (SQLite, AI Search
rebuild) runs once at the end.

- Task 1: `0d90ecca0`. WAL SQLite tests (audit log SaveAsync insert+update, Connections save) fail with SQLite Error 5 when the helper is disabled and pass with it (5/5 runs); build 0 errors; dotnet test Unit 2975, Integration 44, Cms 1 all pass; dotnet format and devkit checks clean; reviewer PASS in 2 rounds; smoke = WAL tests through the real repositories, no demo site
- Task 2: `85f5d2ae6`. WAL tests: 5 fail with SQLite Error 5 on old code, 12/12 pass with fix (3 runs); build 0 errors; dotnet test Search 64/64 pass; dotnet format verify clean on changed files; devkit checks clean; reviewer FAIL round 1 (using-group whitespace only), fixed, no code change; smoke = WAL tests through real EFCoreAIVectorStore, no demo site
- Task 3: `2b52a4fbb`. WAL tests fail without the helper (5/5 DbUpdateException) and pass with it (Agent 3, Prompt 2, 3 runs); build 0 errors; dotnet test Agent 950+109, Prompt 204+47 pass; dotnet format clean on changed files; devkit checks clean; reviewer PASS round 1; smoke = WAL tests through real repositories, no demo site
- Task 4: `5ed4291a2`. WAL test fails without the helper (DbUpdateException, SQLite Error 5) and passes with it; build 0 errors; dotnet test Workspace Unit 269 + Integration 11 pass; dotnet format clean on changed files; reviewer PASS round 1; smoke = WAL test through real EFCoreAIConversationRepository, no demo site
- Fold-in after whole-branch review: `9988f84f8`. Upsert is update-first, then insert; keeps the row Id
  and SQL Server last-wins; Search 65/65; WAL upsert tests fail if a read is put first; reviewer PASS
- Finish: full root suite `dotnet test Umbraco.AI.slnx` all pass (Core Unit 2975, Agent 950+109, Prompt
  204+47, Search 64, Workspace 269+11, others); whole-branch review PASS (note on the SQL Server upsert
  race folded in above). Demo site (v18, SQLite WAL, audit log + analytics on): Settings > Search >
  Rebuild Index on UmbAI_Search went 60 -> 2 -> 60 vectors in about 19 s, with a Save and publish of
  Home during it; 0 "database is locked"/SQLite Error/517 lines, 0 audit logs left Running. PASS
