# Build log

Demo site: https://127.0.0.1:44301 · start: `cd demos/v18/Umbraco.AI.DemoSite && dotnet run --launch-profile DemoSite` · log: `/private/tmp/claude-501/s/573560283396/scratchpad/demo-site.log`

PR: https://github.com/umbraco/Umbraco.AI/pull/854 (draft, push after each finished task)

## Carried forward from reviews

- **From T1, for the PR:** undoing the migration on SQL Server cuts context lists longer than 4000 characters.
- **From T2, for T29 and T10:** the stream loads project context through the owner-only `GetProjectAsync`, so a member's run would get none (T9 added `GetProjectForReaderAsync`, which also admits Viewers, so check the sender's level); and the member check costs more than the one extra query SPEC allows (a member's read of a
  project chat also asks once whether they have the owner's controls).
- **From T3 and T4:** code that needs both rows locks the conversation, then the project
  (T5 did the project side). The run lock (T7) only touches the conversation row.
- **From T3, for T10 (decided, see SPEC R19):** a run checks the sender only; T25 checks everyone when they attach.
- **From T3, for T16 and T19:** a member's save must send other people's resources back unchanged (position aside), and a new resource a member adds comes back with a new id, so reload from the response.
- **From T3 and T7:** CI never runs `SqlServerAttachmentLockTests` or
  `SqlServerOwnershipLockTests` or `SqlServerRunLockTests` (opt-in, projects included). Set `UMBRACO_AI_TEST_SQLSERVER` and run them by hand when
  these repositories change.
- **From T4, for T29:** run session state is per conversation, so remembered tool
  approvals might carry over to other members and to a new owner.
- **From T4, for T13 and T14:** changing a Collaborator to Viewer publishes no notification, so
  decide how their queued messages and hub features are dropped.
- **From T4, for T22:** Collaborative shares send today's email, which says the recipient can't
  send messages.
- **From T5, for T10 (security):** when a run loads project instructions,
  contexts, resources or memory, check the sender's access to the project, not to the chat. A
  chat-only share gives chat access and no project access.
- **From T26, for T29:** the project's owner can now run a chat whose starter is away, and
  gets its stored run session state, remembered tool approvals included.
- **From T26, for T13 and T14:** leaving or being removed from a project also moves the owner's
  controls on that person's chats to the project's owner, and being added back moves them back.
  Nothing is published for it beyond the project's members-changed notification.
- **From T26, for T29 (security):** `Umbraco.AI.Agent`'s `GetFileController` has no
  per-chat access check. `AIFileStore` only lets the uploader read a file, so a removed starter or
  member who kept a URL can still download the files they uploaded to the chat (against SPEC R11),
  and other members can't open each other's files through this route.
- **From T5, for T14:** project shares are gone by `AIProjectDeletedNotification`, so collect
  members before the delete. Changing Collaborator to Viewer publishes nothing. The project and
  conversation saved and deleted notifications are published with the request's token, so a
  client disconnect can skip handlers (older code); publish them as the share notifications are.
- **From T25, for T20:** the refusal message doesn't name the refused item. The client's `#write`
  (`conversation-workspace.context.ts`) updates the screen first and doesn't roll back, so after a
  403 every later save resends the item and fails too: roll back as well as showing the message.
- **From T25, hardening (not scheduled):** allow a blank `contentId` only when every key of that
  name is blank (today a mixed-case duplicate is stopped by the parser throwing); cover the
  "saved back untouched" round trip through the real repository; another package's resource type
  can now make an owner's save answer 500 or 403 if it fails to resolve.
- **From T25, for the PR:** existing single-user behaviour changes. A context holding any page or
  media the person can't read can no longer be attached by them (before, the run left that part
  out), and someone without the Content section can't attach a context that holds a page.
- **From T6, for T12 (required before snapshots reach other members):** a snapshot part's
  `filename`, type and MIME type are written by the client and not checked. Take the label from
  `IAIFileStore` (or drop the client's) before relaying. A snapshot is only sent when files are
  rewritten, so members can't learn sender names from it in general.
- **From T8, for T10 and T16:** only user messages keep the client's AG-UI id. A streamed reply's
  assistant and tool ids come from `AGUIEventEmitter`, the stored `ChatMessage.MessageId` from the
  model response. Store the streamed ids, or match replies another way, or a streamed reply shows
  twice after a refetch.
- **From T6, for T10:** `AIResentTurnMerger` anchors only on the last user message, so if
  another member posts between someone's frontend tool call and its result, the model can get the
  call twice. The resume path still doesn't drop client-resent messages before the model.
- **From T7, for T10 (run lock wiring):** start the heartbeat timer with
  `ExecutionContext.SuppressFlow()` so it doesn't share the request's database scope, and stop and
  await it before releasing. Release outside any open scope. When a take fails with no holder
  (the run just ended or the chat was deleted), retry once, then 404 if the chat is gone, else
  409 with a null `activeRunUserKey`. Release if a later setup step refuses or throws, or the
  stream is never read. Decide what a run does when `HeartbeatAsync` returns false; one failed
  database call shouldn't end the stream. The lock is internal and the stream controller is
  public, so don't add it to a public constructor.
- **From T7, for T10 (no task names it):** SPEC has `DELETE .../messages/after-last-user` answer
  409 while a reply runs. Holding the run lock around the delete does it.
- **From T8, for T10 (no task names it):** `DELETE .../messages/after-last-user` is for the owner
  or the member who sent the last user message, 403 for anyone else, and 409 while a reply runs.
- **From T8, for T15 and T18:** the current client lists a Viewer's chats but can't open them;
  they open through `shared-view`.
- **From T8 (check):** `isArchived` is the owner's setting but is shown to members, and it hides
  the chat from their lists too.
- **From T8, for T10:** `GetConversationForMemberAsync` also checks project access for internal callers that don't use the result (last user message text, last assistant agent id, the first read in attachment saves). SPEC allows the stream one extra query, so move the check to the callers that return the chat if the stream uses this path.
- **From T8, to decide:** a pin stays on the chat through hand-over, so the new owner sees the old owner's pin. SPEC says nothing about it.
- **From T8, for T22:** the invite email wasn't verified live: the demo site's mail pickup folder `umbraco/Data/TEMP/Emails` doesn't exist, so sends fail with `DirectoryNotFoundException`.
- **From T9, small:** `PUT /projects/{id}` still answers 404 when a handler cancels the save;
  `AIProjectSaveCancelledException` can now answer 400.
- **From T23, for T29 (security):** `GetMessages` skips the held-memory
  redactor when the reader is the chat's current owner, so a new owner can read the old owner's held
  "about you" text, and an owner would see a Collaborator's. Redacting the owner's read too fixes
  both (it already shows held text to anyone who can write that space) but changes T4's decision and
  its test. Found by reading the code, not reproduced. Saved "about you" `remember` results also
  stay visible to other members in the history.
- **From T23, for T29 and T12:** stored history reaches the model, and possibly snapshots,
  unredacted, so a chat-only Collaborator's run could surface held project memory text.
- **From T23, for T29 (decided, SPEC R24):** a chat-only member's run in a project chat still claims the
  project's memory space, so it reads and saves nothing. The per-chat frozen memory list also
  shrinks and adds "removed" notes when senders alternate (nothing of another sender's is injected).
- **From T23, for T24:** `conversation-context-panel.element.ts` shows memory actions only for a
  chat that isn't shared to you, and fetches project memory for the owner only.
- **From T23 (not scheduled):** `UserHasActiveLiveShareAsync` has no production caller now; it is
  public and has shipped, so it stays unless someone obsoletes it.
- **From T27, for T28:** regenerate the client (T15). `orderBy` values appear as `LastActivity`,
  `Name`, `Created`; the operation is still `getAll`. A chat's owner name is `startedByName` and
  its `hasActiveShares` counts shares of the chat only, not of its project.
- **From T27 (not scheduled):** the older `search` branch in `EFCoreAIConversationRepository` uses
  `ToLower()`, which follows the request culture (a Turkish user's capital I can miss on SQL
  Server), and doesn't fold non-English letters on SQLite.
- **From T27, for the PR:** on SQLite, name order folds A to Z only, so "Ærø" sorts after "Z".
  `ProjectChatsListTests` also has opt-in SQL Server runs CI never does.

## Tasks

- **Baseline** (22-12-2026, after merging `v18/dev`): Workspace solution builds with 0 errors; 269 unit tests (3 skipped) and 11 integration tests pass; all frontends build.
- **T1** `70e0c46f2` Workspace solution build 0 errors; unit 285 passed, 3 skipped; integration 18 passed; format and pre-review checks clean; review PASS in 1 round; demo site smoke PASS through the Management API on SQLite (migration applied, old-form chat contexts read and saved, new project and chat with contexts saved and re-read; old-form project row not checked live, covered by integration test only; UI not driven). SQL Server: migration generated; its SQL scripts were applied up and down on a throwaway SQL Server 2022 container by the reviewer, but no site or repository run on SQL Server.
- **T2** `33f450b12` Workspace solution build 0 errors; unit 340 passed, 3 skipped; integration 32 passed; format and pre-review checks clean; review PASS in 2 rounds (round 1: format only); demo site smoke PASS through the Management API on SQLite (member reads messages of a Collaborative share, 404 before sharing, on a Live share and after revoke; writes and GET by id refused; project owner lists and reads a member's chat). Not run: shared-project access live (no sharing endpoint until a later task), a non-admin member, SQL Server, UI.
- **T3** `0665ce920` Workspace solution build 0 errors; unit 415 passed, 3 skipped; integration 36 passed, 8 skipped (the opt-in SQL Server lock tests, which passed 8/8 on a throwaway SQL Server 2022 container, run by builder and reviewer); format clean; pre-review checks: one test-skip finding kept and accepted by the reviewer; review PASS in 2 rounds (round 1: SQL Server race, unreadable settings); demo site smoke PASS through the Management API on SQLite (attribution stored and not forgeable, old rows re-save, projectId rule on create and update, non-owner PUT 404). Not exercised live: the member attachment methods and the access guard (no route until T8/T9), a Collaborator on a shared project, the UI.
- **T4** `3e5955939` Workspace solution build 0 errors; unit 444 passed, 3 skipped; integration 61 passed, 22 skipped (opt-in SQL Server lock tests, which passed 22/22 on a throwaway SQL Server 2022 container, run by builder and reviewer; no persistence change after that run); format: only pre-existing using-block blank lines in untouched lines; pre-review checks: one test-skip finding kept and accepted by the reviewer; review PASS in 2 rounds (round 1: post-commit notification lost on client disconnect); demo site smoke PASS through the Management API on SQLite (Collaborative share, member reads, role change in place, unknown user 400, non-owner 404, revoke, re-share, owner PUT and delete). Not exercised live: leave, stop sharing and hand over (no endpoint until T8), message content and a successful Snapshot share (chat had no messages), SQL Server, UI.
- **T5** `2d7243179` Workspace solution build 0 errors; unit 482 passed, 3 skipped; integration 91 passed, 50 skipped (opt-in SQL Server lock tests); reviewer ran all 141 with none skipped on a throwaway SQL Server 2022 container, read-committed snapshot on and off; format: only pre-existing using-block blank lines in untouched lines; pre-review checks clean; review PASS in 1 round; demo site smoke PASS through the Management API on SQLite (project create, read, list, update, attachments, delete; chats inside a project; delete refused with own chat; non-member 400/404). Not exercised live: the project share service, a shared project and the other-members'-chats delete refusal (no route until T9), SQL Server, UI.
- **T25** `fec9d02b3` Workspace solution build 0 errors; unit 542 passed, 3 skipped; integration 91 passed, 50 skipped (opt-in SQL Server lock tests, not run; no persistence change); format and pre-review checks clean; review PASS in 1 round; demo site smoke PASS through the Management API on SQLite (member owner: 403 on create, update and repoint with unreadable content and contexts, saved with readable; older chat and project re-saved after access was narrowed; admin content and media create; deleted and recycled pages still accepted for a root start node, not tried with a limited one). Not exercised: attachment-save routes (none until T8/T9), UI, SQL Server.
- **T6** `fd704cb7d` Both solutions build with 0 errors; Workspace unit 573 passed, 3 skipped; integration 93 passed, 56 skipped (opt-in SQL Server); all 149 integration tests passed on a throwaway SQL Server container after the persistence change (none since); Agent unit 966, integration 109 passed; format and pre-review checks clean; review PASS in 3 rounds (rounds 1 and 2: a resent message could be credited to a colleague by swapping its attachment); demo site smoke PASS through stream-agui with Anthropic on SQLite (reply finished, sender stored on user rows only, snapshot carried the real name over a forged one). Not exercised live: two different users in one chat, SQL Server, UI.
- **T7** `9984c06af` Workspace solution build 0 errors; unit 573 passed, 3 skipped; integration 107 passed, 60 skipped (opt-in SQL Server); all 167 passed with none skipped on a throwaway SQL Server 2022 container (builder, including concurrent takes); no pending model changes on either provider; format clean; one pre-review finding kept (opt-in Assert.Ignore, judged fine); review PASS in 1 round; demo site smoke PASS on SQLite (new chat, one Anthropic turn, rename, re-read). The lock has no caller until T10, so it was not exercised live; the amended migration was not applied to a fresh demo database (the column was added by hand to the existing one).
- **T26** `d50584903` Workspace solution build 0 errors; unit 619 passed, 3 skipped; integration 201 passed with none skipped, on a throwaway SQL Server 2022 container (removed after); format and pre-review checks clean; review PASS in 2 rounds (round 1: the chat list query scanned every chat on SQL Server); demo site smoke PASS through the Management API on SQLite (chats with no project and in the caller's own project: create, list, search, open, rename, pin, archive, one Anthropic turn, truncate, move in and out, delete; project delete refused while a chat was in it). Not exercised live: a departed starter or the project's owner standing in (no project sharing endpoint until T9), a second user, chat sharing, attachments, SQL Server, UI.
- **T8** `2a2e3cffd` Workspace solution build 0 errors; unit 687 passed, 3 skipped; integration 202 passed with none skipped on a throwaway SQL Server container (after that only using order and one unit test changed); pre-review checks clean; review PASS in 2 rounds (round 1: snapshot with no cutoff, reply ids, owner-only fields); demo site smoke PASS through the Management API on SQLite with two users (share, member read, attach, refused remove, leave, hand over, stop sharing, Viewer live and snapshot; member user put back and disabled). Not exercised live: anything through a project share (no endpoint until T9), sending as a member (T10), member resource attachments, truncate as a Collaborator, the invite email, SQL Server, UI.
- **T9** `8b258391a` Workspace solution build 0 errors; unit 734 passed, 3 skipped; integration 203 passed with none skipped on a throwaway SQL Server 2022 container (removed after), and 125 passed, 78 skipped after the fix round (no repository change); format and pre-review checks clean; review PASS in 2 rounds (round 1: members could not read a project's shares); demo site smoke PASS through the Management API on SQLite with two users (share, member reads and starts a chat, attachments, leave, stand-in, re-add, delete refused, Viewer, hand over, stop sharing; member user put back and disabled, its demo password changed). Not exercised live: sending as a member (T10), owner removing one share, hand over with leave, content and media resources, invite email, SQL Server, UI.
- **T23** `c513f4dc8` Workspace build 0 errors; unit 772 passed, 3 skipped; integration 125 passed, 78 skipped without SQL Server (no repository changed, opt-in tests not run); review PASS in 1 round; live two-user Management API smoke on SQLite PASS for Collaborator, Live Viewer, Snapshot Viewer, removed user and chat-only member on a chat and a project, plus held text hidden from the Live Viewer. A member's own chat turn is not exercised until T10.
- **T27** `b9d81a8b7` Workspace build 0 errors; unit 808 passed, 3 skipped; integration 278 passed, none skipped, on a throwaway SQL Server container (removed after); review PASS in 2 rounds (round 1: name filter followed the request culture); pre-review check: one kept finding (opt-in SQL Server Assert.Ignore); two-user Management API smoke on the SQLite demo site PASS (715 checks: filters, orders, paging, stranger empty page, Collaborator share list, owner-only hasActiveShares, today's call). Not exercised: UI, live SQL Server site.
