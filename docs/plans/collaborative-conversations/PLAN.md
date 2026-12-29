# Plan: Collaborative conversations

Tasks run top to bottom, in the order listed (T23 to T33 were added later, so the numbers jump).
A repository scope that reads before it writes starts with `BeginWriteAsync`
(`DbContextWriteFirstExtensions`), or SQLite can lock. Paths are under `Umbraco.AI.Agent.Copilot.Workspace/src/` unless they
start with another product. Every server task runs `dotnet build` and `dotnet test` on the
Workspace solution; every frontend task runs `npm run build:copilot-workspace` (and
`build:agent-ui` when it touches the chat library) and the matching `npm run test:*`.

## Core

- [x] **T1** - story: S1 (1, 2), S2 (3), S4 (7), S5 (1, 4), S7 (1). Domain and storage. Add
  `AIConversationShareScopeMode.Collaborative = 2`; `AIMessage.SenderUserKey`;
  `AIAttachedResource.AddedByUserKey`; `AIConversation.ContextAddedBy` and
  `AIProject.ContextAddedBy` (context id to user key); `AIProjectShare` (same shape as
  `AIConversationShare`, no cutoff). Entities: rename `ContextIds` to `Contexts` on the
  conversation and project entities, unlimited length, writing `[{"id","addedBy"}]` and reading
  both forms; `SenderUserKey`, `AddedByUserKey`, `ActiveRunUserKey`, `ActiveRunHeartbeatAt`
  columns; `ProjectShare` table with the filtered unique index. One
  `UmbracoAIConversations_Collaboration` migration for SQL Server and SQLite.
  Commit 7dc85d11 is an earlier, reverted and unreviewed try at this task: use it as a starting
  point, checked against today's code.
  Acceptance: factory round-trip tests for both `Contexts` forms; migrations apply on SQLite in
  the integration tests.
  depends-on: none

- [x] **T2** - story: S2 (1, 6, 7), S7 (2). `IAIConversationAccessService` returning `Owner`,
  `Collaborator`, `Viewer` or `None` for a chat (its own shares, then its project's shares) and
  for a project. `AIConversationService` reads (messages, last user text, last agent) allow
  Collaborators; writes stay owner-only except where later tasks open them. `GetConversationAsync`
  keeps its owner-only meaning; a new `GetConversationForMemberAsync` returns the chat for owner
  or Collaborator. Paged list includes chats in projects shared with the caller as Collaborative.
  Acceptance: unit tests for each access level, including project-derived access and revoked
  shares.
  depends-on: T1

- [x] **T3** - story: S5 (1, 2, 5). Attribution on save. The conversation and project services
  diff old and new `ContextIds` and resources: new items get the caller as `AddedBy`; removing
  someone else's item as a non-owner throws a forbidden error. New
  `UpdateConversationAttachmentsAsync` and `UpdateProjectAttachmentsAsync` for members (contexts
  and resources only). Project instructions stay owner-only.
  Acceptance: unit tests for add, own remove, other remove (member and owner), and legacy rows
  with no attribution.
  depends-on: T2

- [x] **T4** - story: S1 (1, 3, 4), S6 (1, 2, 3, 4, 5). Conversation share service: Collaborative
  shares; `LeaveConversationAsync` (revokes own share; owner refused); `StopSharingConversationAsync`
  (revokes all, owner only); `TransferConversationOwnerAsync(userKey, leave)` (target must be an
  active Collaborator; old owner gets a Collaborative share unless leaving; target's share
  revoked; null senders and contributors filled with the old owner's key, one transaction).
  Each publishes a notification naming the users who lost access.
  Acceptance: unit tests for each path, including the transfer backfill.
  depends-on: T3

- [x] **T5** - story: S7 (1, 2, 4), S8 (2). Project shares: `IAIProjectShareRepository` (EF),
  `IAIProjectShareService` (share Live or Collaborative, list, revoke, leave, stop, transfer),
  `AIProjectShareCreatedNotification`. Access service reads project shares.
  Acceptance: unit tests mirroring T4 for projects; Snapshot rejected.
  depends-on: T4

- [x] **T25** - story: S5 (1, 2). Attach checks for owners. The access check T3 made for a
  non-owner's new or repointed contexts and resources applies to every caller, on chat and project
  create, update and attachment saves (SPEC R19). Unchanged items are not re-checked.
  `AIAttachmentForbiddenException` answers 403 on the existing create and update endpoints. A run
  keeps checking the sender only.
  Acceptance: unit tests for an owner adding, repointing and re-saving content, media and contexts
  they can and can't use, on create and update; controller tests for 403.
  depends-on: T5

- [x] **T6** - story: S2 (3, 4). Sender stamping. `ConversationChatHistoryProvider` stamps
  `SenderUserKey` from the acting user on user messages it persists. AG-UI snapshots carry the
  sender's `name`, set on the snapshot only so it never reaches the model.
  Acceptance: unit tests that a member's run stores their key and a snapshot carries the name.
  depends-on: T2

- [x] **T7** - story: S4 (3, 7). Run lock: `AIConversationRunLock` with `TryTakeAsync`,
  `HeartbeatAsync`, `ReleaseAsync`, each one conditional `ExecuteUpdateAsync`; stale after 90
  seconds without a heartbeat.
  Acceptance: integration tests on SQLite: second take fails, stale lock can be taken, release
  frees it.
  depends-on: T1

- [x] **T26** - story: S7 (2, 4). Chats whose starter left the project (SPEC R21). The access
  service gives a chat's starter Owner only while they own its project or are an active
  Collaborator there, and gives the project's owner Owner-level access while the starter isn't.
  Hand over and moving the chat out stay with the starter. Owner checks that compare `UserKey`
  directly, reads and lists included, follow the same rule. Replaces T5's behaviour, where people
  who left kept their chats.
  Acceptance: unit and integration tests for leave, remove, stop sharing, demotion to Viewer,
  project hand-over and re-adding, for the starter, the project's owner and another member; the
  project's owner can delete such a chat, then the project.
  depends-on: T5, T6

## Management API

- [x] **T8** - story: S1, S2 (4, 6), S5 (3), S6 (1, 3, 4). Conversation endpoints per SPEC:
  `scopeMode` accepts `Collaborative`; `shared-view` adds `access` and senders; `messages`
  open to members with `senderUserKey`/`senderName`; `PUT {id}/attachments`; `DELETE
  {id}/shares/me`; `DELETE {id}/shares`; `PUT {id}/owner`; responses add `contextAttributions`
  and resource `addedByUserKey`/`addedByName`; list adds `access`, and
  includes chats from projects shared with the caller as Viewer; `shared-view` also accepts a
  project share (SPEC R20).
  Acceptance: controller unit tests for each status code in SPEC.
  depends-on: T4, T6

- [x] **T9** - story: S7, S8 (2). Project share endpoints under `/projects/{id}`: `POST/GET
  shares`, `DELETE shares/{userKey}`, `DELETE shares`, `DELETE shares/me`, `PUT owner`, `PUT
  attachments`, and `GET /projects/shared-with-me` with its service query; `GET /projects/{id}`
  opens to members and Viewers (SPEC R20); project responses add `access` and
  attribution.
  Acceptance: controller unit tests for each status code.
  depends-on: T5, T8

- [x] **T23** - story: S2, S7. Memory access. `WorkspaceMemorySpaceResolver` resolves chat and
  project memory through the access service, per SPEC R18; the section check stays. Reads on the
  member paths keep hiding held memory text from people who can't change it.
  Acceptance: unit tests for owner, Collaborator, Live Viewer, Snapshot Viewer, revoked and
  no-section users, for a chat and a project; a chat-only member can't read its project's memory.
  depends-on: T5, T8

- [x] **T27** - story: S9. Search and page a project's chats. `GET /conversations` takes the
  optional parameters in SPEC "Project chats" and returns who started each chat, with names looked
  up in one batch. Sorting and paging run in the database, with a stable tie-break. Parameters it
  already has keep their names.
  Also what the "shared" signs need: chat rows, the by-id chat and project responses add the
  owner's name and a correct `hasActiveShares` (filled for the owner only), in batched queries; and
  `GET /conversations/{id}/shares` opens to Collaborators, as T9 did for projects. The Workspace
  `CLAUDE.md` describes project sharing and its routes.
  Acceptance: unit and integration tests for each filter and order, paging with no gaps or repeats,
  each access level, and today's call unchanged.
  depends-on: T8, T9

- [x] **T29** - story: S2, S5. What a member's run loads, and what others see of it (SPEC R24).
  Must land before T10 lets members run.
  Reads: held memory text is hidden by the reader's own memory rights for everyone, the chat's owner
  included (replaces T4's exception); the text of an "about you" memory in a saved tool call or
  result shows only to the person it is about.
  Runs: stored history goes to the model with the same text hidden for the sender; project
  instructions, contexts, resources and memory load only when the sender has access to the project,
  so someone with only the chat runs without them; the frozen memory list and stored tool approvals
  are kept per sender.
  Files: anyone who can read the chat can open the files uploaded to it, and someone who has lost
  access can't, their own uploads included.
  Acceptance: unit tests for each, by role, after a hand-over and after being removed; the
  Umbraco.AI.Agent solution builds and its tests pass.
  depends-on: T23, T27

- [x] **T10** - **wire: run lock and member access into `stream-agui`.** story: S2 (1, 6), S4 (3,
  7). The stream controller resolves the chat through the access service, takes the run lock (409
  with `activeRunUserKey`/`activeRunUserName` when held), heartbeats every 30 seconds while
  streaming, and releases when the stream ends, fails or is cancelled.
  Acceptance: unit tests for 404/409 and release on completion and on cancel.
  Acceptance: one person's stored approvals and session state never apply to another sender's run.
  depends-on: T7, T8, T29

- [x] **T32** - story: S2 (1, 3). Keep what a stopped or failed run produced. A run takes no agent
  or tool output from the request (T10), so a reply that is stopped, dropped or fails now loses its
  partial text and its finished tool calls, private chats included. The server saves what it made
  itself before releasing the run lock, with a token that isn't cancelled: the user message, the
  text streamed so far, and finished calls with their results; unfinished calls get an "Aborted"
  result. Never read any of it from the request. Before release and before T16.
  Acceptance: unit tests for cancel, disconnect and mid-turn failure; the next run sees the
  finished tool results.
  depends-on: T10

- [x] **T30** - story: S10. Personal pins and archiving (SPEC R25, R26). A per-user row for a chat
  holds its pin and its "archived for me"; the chat's own archived flag means for everyone, and only
  its owner sets it. The Collaboration migrations add the table and copy each existing pin to its
  chat's owner. Lists, filters and responses use the caller's own pin and either kind of archive;
  responses say which kind it is. Anyone who can read the chat can pin it or archive it for
  themselves. Rows go when the chat is deleted, and are ignored while a person has no access.
  Acceptance: unit and integration tests by role for both kinds, hand-over, leaving and coming back,
  and the migration keeping existing pins and archived chats; the list keeps its speed.
  depends-on: T10, T27

## Hub

- [x] **T11** - story: S3 (1, 2). `CopilotWorkspaceHub` (`Watch`, `Unwatch`, `Typing`), its
  connection map, and routes mapped through an `UmbracoPipelineFilter`, with the backoffice
  bearer token and section policy. Every method re-checks access.
  Acceptance: unit tests for the connection map and access checks; hub registered in DI.
  depends-on: T2

- [x] **T12** - **wire: fan-out into `stream-agui`.** story: S3 (1, 3, 5, 6). The stream
  controller wraps the AG-UI event stream: `runStarted`, each event as `aguiEvent` with `runId`
  and `seq`, and `runFinished`, sent to other members' watching connections through a bounded
  queue that never blocks the sender. Access checked when each message is sent.
  Acceptance: unit tests that events reach watchers in order, the sender's stream is unchanged,
  and a failing send doesn't stop the run.
  depends-on: T10, T11

- [x] **T33** - story: S4. Keep a waiting approval open when somebody else posts (SPEC R27). Test
  first: a throwaway program with the real agent, function invoker and history provider, then real
  Anthropic, showing that a colleague's turn works while a request waits, that approving afterwards
  runs the action once with a history the model accepts, and what happens when the model asks for the
  same action again. If it fails, stop and build the fallback in R27 instead. Server only: the
  waiting and cancelled states the chat shows are part of T16 and T17.
  Acceptance: unit and integration tests for approve, deny, the sender's own new message, several
  colleagues' turns in between, a second request for the same action, lost access, hand-over, redo
  and a stopped run while a request waits; private chats
  change only in the order and wording of a cancelled request (see the T33 notes in BUILD-LOG).
  depends-on: T12

- [x] **T13** - story: S4 (1, 2, 3, 4, 6). Hub queue: `Queue` and `Unqueue`, an in-memory queue
  per chat, `queueChanged` to members, `yourTurn` to the oldest connected sender when a run ends,
  items dropped when their connection closes. `Watch` returns the active run and the queue.
  Acceptance: unit tests for order, turn hand-off, disconnect and rebuild after `Queue` again.
  depends-on: T12, T33

- [x] **T14** - story: S3, S6 (1, 2, 3), S7 (3). List changes: `conversationChanged`,
  `projectChanged` (with `conversationAdded` on a shared project chat's first save, from
  `AIConversationSavedNotification`), and `accessRemoved` on revoke, leave, stop sharing and
  delete.
  Acceptance: unit tests for each notification handler.
  depends-on: T13, T9

- [x] **T34** - story: S3, S6, S7 (gaps T14 found). The changes that still tell nobody: moving a
  chat into, out of or between shared projects (people who gain it get `conversationAdded`, people
  who lose it get `accessRemoved` and their queued messages go), archive for everyone, a project
  rename and a project's attachments. SPEC's hub section gets the new `change` values, and R13 and
  R16 say what T14 built: Viewers get no `conversationAdded`, and someone lowered to Viewer gets one
  `members` event.
  Acceptance: unit tests per handler for who gets the event and who must not, including a direct
  share that survives the move.
  depends-on: T14

## Frontend

- [x] **T15** - story: all. Regenerate the Workspace OpenAPI client for the new endpoints and
  fields.
  Acceptance: `npm run build:copilot-workspace` passes against the new client.
  depends-on: T9, T10

- [x] **T16** - story: S2 (5), S3 (2, 4), S4 (1, 5). Chat library (`Umbraco.AI.Agent.UI`):
  optional `sender` on messages with name and the other-person pink; typing indicator; queued
  message element with edit and delete; a way to apply AG-UI events from outside a run
  (`observeRun`). A waiting approval shows who it waits for, with buttons only for that person, and
  a cancelled one says why (R27).
  Acceptance: vitest for each component and `observeRun`; `npm run build:agent-ui`.
  depends-on: T32. parallel-group: A

- [x] **T35** - story: S3 (gap T16 found). `toolApprovals` on the messages read also returns the
  `title`, `message` and `confirmPhrase` of a waiting approval, worked out when read, and only to the
  person it waits for. Regenerate the Workspace client. Without it an approval opened again later
  shows raw arguments and skips the typed confirm phrase.
  Acceptance: unit tests for who gets the fields, a tool that is gone, and one that throws;
  `npm run build:copilot-workspace`.
  depends-on: T33, T16

- [x] **T17** - **wire: hub into the Workspace chat.** story: S3, S4. Hub context (one connection
  per tab), watch controller applying hub events to the open chat, typing signals, refetch on
  `runFinished`, `seq` gap and reconnect; queue controller sending on 409 to `Queue`, running on
  `yourTurn`, edit and delete.
  Acceptance: vitest for both controllers with a fake hub; build passes.
  depends-on: T13, T15, T16, T35

- [x] **T18** - story: S1 (2, 5), S6 (6). Share picker: Role and Updates fields; "Shared with"
  labels; `uai:share` entity type with Make owner and Remove entity actions rendered as row
  buttons by the list; Stop sharing under the list.
  Acceptance: vitest for the label helper and the action conditions; build passes.
  depends-on: T15

- [x] **T19** - story: S6 (1, 4, 5). Leave entity actions on chats and projects; owner leave
  dialog with Choose new owner (core user picker, `pickableFilter` to Collaborators) and Stay as a
  collaborator; owner with no collaborators sees Delete.
  Acceptance: vitest for the filter and dialog logic; build passes.
  depends-on: T18

- [x] **T20** - story: S5 (1, 2, 3). Attachments in the context panel and project editor show
  "Added by", and the remove button shows only where allowed. A save refused because the user
  can't use an attachment (403) shows a clear message, for owners too (SPEC R19).
  Acceptance: vitest for the permission helper; build passes.
  depends-on: T15

- [x] **T21** - **wire: project sharing into the editor and sidebar.** story: S7 (2, 3, 5).
  "Shared with" box in a right-hand column of the project editor (core user group layout); members get a read-only editor except contexts
  and resources; sidebar applies `projectChanged` and `accessRemoved` live.
  Adding people warns that they see every chat; the project leave dialog says chats stay (SPEC R21,
  R22).
  Acceptance: vitest for the sidebar handler; build passes.
  depends-on: T17, T18, T20

- [x] **T28** - story: S9. Chats tab and "Load more". The project editor's Chats tab on the core
  collection, and a project in the sidebar that loads its own chats when expanded, 10 at a time
  with core's load more button (SPEC "Project chats", R23). Live updates keep the order steady while
  the pointer or focus is in the list. Pinned and recent keep working when a project isn't expanded.
  Acceptance: vitest for paging, de-duplication, the open chat staying visible and the steady order;
  build passes.
  depends-on: T21, T27

- [x] **T36** - story: S4. Hold your own waiting message while the AI is asking you to approve
  something. Today it goes out when the reply pauses, which cancels the request before you can answer.
  While a request to you is open, your queued messages in that chat don't get a turn and don't count
  as missed; other people's do, even from behind. Once you approve or deny, that reply finishes, then
  your message takes its place. A message you type and send after seeing the request still cancels it.
  Acceptance: unit tests for the held turn (yours held, others go, released on approve, deny and
  cancel, no missed turn counted) and vitest for the waiting text; builds pass.
  depends-on: T13, T17, T33

- [ ] **T31** - story: S10. Pin and archive in the backoffice (SPEC R25, R26). Members and Viewers get
  Pin and Archive. The owner of a shared chat gets a dialog, "Archive this chat for just you, or for
  everyone?", with "Just me" preselected. Archived shows which chats were archived for everyone, with
  Restore only where allowed.
  Acceptance: vitest for when the dialog shows and what each choice sends; build passes.
  depends-on: T28, T30

- [ ] **T24** - story: S2, S7. Memory for members in the backoffice. Collaborators get the owner's
  memory actions in the chat's Memory section and the project's Memory tab; Viewers see the same
  list with no actions (SPEC R18).
  Acceptance: vitest for both views by role; build passes.
  depends-on: T21, T23

## Email

- [ ] **T22** - story: S8. Collaborative wording in the existing share email; a project share
  email handler for `AIProjectShareCreatedNotification`.
  Acceptance: unit tests for both templates.
  depends-on: T5
