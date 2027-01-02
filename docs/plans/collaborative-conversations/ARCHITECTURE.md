# Architecture: Collaborative conversations

Collaborative is a third mode on the existing share. A member's message goes through today's
AG-UI SSE endpoint as that member; the server copies every AG-UI event from the run to a new
SignalR hub, which pushes it to the other members' open tabs. A message sent while another reply
runs waits in the sender's own tab, and the hub tells that tab when its turn comes.

![Two members send at once: one runs, the other queues](./diagrams/collaborative-run.svg)

## Decisions

- **Collaborative is a new `AIConversationShareScopeMode` value (`Collaborative = 2`)** on the
  existing `umbracoAIConversationsShare` table, not a separate members table. One list of who
  has access, one picker, one revoke path. The stored values don't change. The UI speaks in
  roles, matching `AIConversationAccessLevel`: Owner, Collaborator (Collaborative) and Viewer
  (Live or Snapshot), so "Live" is never offered beside "Collaborative" (SPEC).
- **Projects get their own share table**, with Live and Collaborative only. Snapshot needs one
  cutoff message, and a project has many chats.
- **Access goes through a new `IAIConversationAccessService`**, which returns `Owner`,
  `Collaborator`, `Viewer` or `None`. Each write states the level it needs. Rejected: widening
  `GetConversationAsync`'s owner check, for the reason the shipped share's decision 1 gives
  (every write path would inherit the wider check by accident).
- **The stream endpoint stays plain AG-UI.** `POST …/stream-agui` still takes a
  `RunAgentInput` (`AGUIRunRequest`) and returns AG-UI events, with no new request fields. The
  sender comes from authentication. The sender's name travels in AG-UI's own `name` field on
  user messages (`AGUIMessage.Name`). Refusals before the stream starts stay HTTP statuses (403,
  404, 409), as the endpoint already does; anything after the stream starts is a `RUN_ERROR`
  event.
- **SSE stays for the sender; SignalR only fans out to other members.** Rejected: moving all
  chat to SignalR. Runs need the sender's own HTTP request (tools, content and media lookups and
  agent limits all read the acting user from it), the sidebar Copilot shares the same chat
  library, AG-UI is request plus SSE, and chats nobody shares shouldn't depend on SignalR.
- **Our own hub, `CopilotWorkspaceHub`**, not core's server-events hub: core's `ServerEvent`
  has no payload. The hub's `aguiEvent` carries a filtered copy of the AG-UI event JSON, so a watching
  tab feeds it through the same AG-UI event handling (`AgentClientCallbacks`) as the sender's
  tab. Typing, the queue, members and list changes are hub messages of their own, never AG-UI
  events, so the AG-UI stream stays to the spec.
- **The hub keeps its own map of user key to connections**, the same shape as core's
  `UserConnectionManager`, plus which chat each connection is watching. Reply text goes only to
  connections watching that chat; list changes go to all of a member's connections. Rejected:
  SignalR groups (stale after a revoke) and a global `IUserIdProvider` (would change core's hubs
  too).
- **A load-balanced backoffice needs a SignalR backplane** for live updates and the queue's
  order to reach members on another server. Without one, members on other servers catch up when
  they reopen the chat or reconnect, and the run lock still stops two replies running at once.
- **One run at a time, with a lock on the conversation row** (`ActiveRunUserKey`,
  `ActiveRunHeartbeatAt`, and `ActiveRunLockId`, which tells one user's two runs apart). `stream-agui` takes it with a conditional update, so it holds across
  servers, and returns 409 while it's held. This is the only server state for turn-taking. The
  lock is released when the run ends, fails or the sender disconnects. While a run streams, it
  refreshes `ActiveRunHeartbeatAt` every 30 seconds; a lock not refreshed for 90 seconds is
  stale and can be taken, which only happens if a server dies mid-run. Rejected: a fixed
  timeout (too long to wait after a crash, too short for a long run with many tool calls).
- **The queue lives in the senders' tabs; the hub keeps a copy to share it.** A tab that sends
  while a reply runs keeps the message and calls the hub's `Queue`; the hub adds it to an
  in-memory list per chat and sends `queueChanged` to the members. When a run ends, the hub sends
  `yourTurn` to the sender of the oldest item who is still connected, and their tab sends it to
  `stream-agui` as a normal message. If two tabs race, the lock picks one and the other stays
  queued. A sender with an approval request waiting gets no turn (SPEC R7): the hub reads who has
  one from the saved messages and keeps the answer until a run can have changed it; `Queue` carries
  the tool call ids the sender had on screen, and `Defer` hands back a turn a tab's card stops, putting only that sender off.
  When a connection closes, its items leave the list; closing the tab drops your queued messages,
  as in Claude. After a server restart or a reconnect, tabs call `Queue` again for
  what they hold, so the hub's copy rebuilds itself. Rejected: a queue table and endpoints (more
  to store, migrate and expire, for messages that aren't messages yet), and the server running a
  queued message itself (frontend tools and approvals live in the sender's browser).
- **The database is the one copy of the message list; tabs reconcile to it.** Each
  saved user message keeps the AG-UI message id the sender's tab gave it, in `ContentJson`
  (`AIMessage.Id` is a separate server id), and the messages endpoint returns it, so those copies
  match by it. A streamed reply's assistant and tool ids are made while streaming and are not the
  ones saved, so the endpoint returns none for them. A refetch therefore replaces the thread with
  the saved rows instead of matching streamed replies to them, and keeps after them only what isn't
  saved: a run still being shown, a failed, blocked or cancelled turn, and anything added while it
  was loading. Every hub `aguiEvent` carries its `runId` and a per-run `seq`. A tab
  that misses a `seq`, reconnects, or gets `runFinished` refetches the messages and replaces its
  streamed copy. `Watch` returns the active run and the queue, so a tab that opens a chat
  starts from the same state as everyone else. A tab that opens a chat mid-reply shows
  "Sam's reply is running…" and then the full reply, rather than the partial text. Rejected:
  buffering each run's events for replay, which only works when the tab and the run share a
  server. Messages are saved in the order their runs took
  the lock.
- **New chats in a shared project appear at once.** A chat exists once its first message is
  saved. `AIConversationSavedNotification` (already published) is handled by the hub's list handler,
  which sends `projectChanged: conversationAdded` with the chat's summary to every project member's
  connections. Their sidebar adds it without a reload. A tab that was offline gets it when it
  refetches its lists on reconnect.
- **A send is checked for access twice.** Once when it arrives, and again once it holds the run
  lock, so someone removed in between gets no last run. Someone removed while their reply is
  already running still gets the rest of that one reply. Watchers are checked before each event
  is sent to them (see "Every hub method re-checks access").
- **Watchers never run anything.** A watching tab applies the copied AG-UI events read-only. It
  never runs frontend tools or answers approval prompts; those reach only the sender, on their
  SSE response.
- **Every run is the sender's run, MCP included.** The MCP client work must check server
  access and look up personal sign-ins by the acting backoffice user, never by the conversation or
  project owner. Shared sign-ins work for any sender whose user group is allowed the server. This
  feature adds nothing to MCP itself; it's a rule that feature has to meet.
- **`contextIds` stays exactly as it is in every public shape.** Agents, profiles, tests,
  conversations and projects all take `contextIds: Guid[]`, and request models don't change.
  The server works out who added what: on save, the service compares the old and new
  `ContextIds`, records the caller against new ones, checks the caller may remove the missing
  ones (R2), and drops their attribution. `AIConversation` and `AIProject` gain
  `ContextAddedBy` (context id to user key); response models gain `contextAttributions`
  (`contextId`, `addedByUserKey`, `addedByName`). Nothing is renamed or made obsolete. Rejected:
  a `Contexts` list replacing `ContextIds` (breaks consistency with the rest of the product, and
  an obsolete `IList<Guid>` proxy silently loses `ContextIds.Add(…)`).
- **Attribution is stored with the list, in one column renamed from `ContextIds` to
  `Contexts`.** Its JSON changes from `["id"]` to `[{"id":…,"addedBy":…}]`. The migration renames
  the column and widens it to unlimited length; the reader accepts both forms, so no data moves.
  The column and the entity property are internal, so the rename touches no public API, and the
  name now says what the column holds. List and attribution are one value written together, so
  they can't drift. The wider column matters: at 4000 characters the new form fits about 40
  contexts, so a chat with more today would fail on its next save. Any limit on contexts is a
  service rule with its own validation message, never the column size. Rejected: child tables
  like resources (a migration that moves data, plus add and remove syncing in the repository, for
  data nothing queries) and a second JSON column (two values to keep in step).
- **The sender is stored on each user message** (`SenderUserKey`); resources store
  `AddedByUserKey`. Rows from before this feature have none, and count as the owner's.
- **A new owner is set by changing `UserKey`.** The old owner gets a Collaborative share row;
  the new owner's share row is revoked, since the owner needs none. In the same transaction,
  every missing sender and contributor is filled with the old owner's key, so "missing means the
  owner" never moves old messages onto the new owner.
- **The owner can't leave without handing over.** Leave, for the owner, opens a hand-over that
  ends with them leaving or staying as a collaborator. With no collaborators, the owner can only
  delete. **Stop sharing is a separate owner action**: it revokes every share row through the
  existing soft-revoke and sends `accessRemoved` to every member. The owner stays.
- **Leaving revokes your own share row** the same way, so the audit trail stays.
- **A chat in a collaborative project has no share rows of its own.** Access comes from the
  project's share. Whoever starts the chat owns it.
- **Row buttons in "Shared with" come from an extension point, not the list.** Each row is a
  `uai:share` entity, and its buttons are the entity actions registered for that type, shown as
  icon buttons in the row's action bar. Make owner (`icon-crown`) and Remove (`icon-trash`) are
  two such actions, each with its own conditions (caller is the owner; row is Collaborative).
  The list renders whatever actions apply and knows nothing about owners, so another feature or
  package can add a row button the same way.
- **Handing over uses core's user picker.** It opens `UMB_USER_PICKER_MODAL` with
  `multiple: false` and a `pickableFilter` that allows only active Collaborative members. No
  custom "choose an owner" list.
- **The email reuses `AIConversationShareCreatedNotification`** and its handler, with wording
  for Collaborative. Projects get an equivalent `AIProjectShareCreatedNotification`.
- **Every hub method re-checks access** (`Watch`, `Typing`, `Queue`), and the broadcaster re-reads
  a member's access when each message is sent (kept for one second, cleared on membership changes), so a revoked user's connection gets no later events. The hub
  takes the backoffice bearer token the same way core's hubs do. Copied events reach watchers'
  browsers through the same sanitising markdown renderer the sender uses; a tool result in them
  discloses no more than the saved message already does.
- **Memory access uses the same access service.** `WorkspaceMemorySpaceResolver` checks the
  owner and Live shares itself today; it asks `IAIConversationAccessService` instead, by the
  `userKey` it's given: write needs Collaborator, read needs a Live share or better. This is the
  step agent memory left for this feature (its SPEC guess 3, R11, R12, R34).
- **Personal notes are left out where others can write.** The memory provider asks
  `IAIConversationAudience` (internal, in Agent Core; implemented by Conversations Core over the
  access service) once per run. Collaborator or above for anyone but the sender, a sender who isn't
  the owner, or an error all count. The answer is part of the frozen list's fingerprint, so sharing
  or unsharing rebuilds it. "You and this agent" notes need no check: a chat others can write in
  claims its project's or its own space first. Model history and tool results are not changed.
- **Sender name, colour and queued messages live in the shared chat library**
  (`Umbraco.AI.Agent.UI`), as optional fields and an optional queue on the chat context, so the
  sidebar Copilot is unaffected until it uses them.

## What changes

**Server: Conversations**

```text
Umbraco.AI.Agent.Copilot.Workspace/src/
├── Umbraco.AI.Agent.Conversations.Core/
│   ├── Access/
│   │   ├── AIConversationAccessLevel.cs          # Owner, Collaborator, Viewer, None
│   │   └── IAIConversationAccessService.cs       # resolves access for a chat or project
│   ├── Conversations/
│   │   ├── AIConversation.cs                     # adds ContextAddedBy, run lock
│   │   ├── AIConversationAudience.cs             # can anyone else write in a chat, for memory
│   │   ├── AIConversationShareScopeMode.cs       # adds Collaborative = 2
│   │   ├── AIConversationService.cs              # attributes context changes to the caller
│   │   ├── AIConversationShareService.cs         # leave, stop sharing, transfer owner
│   │   ├── IAIConversationRunLock.cs             # take / release the run lock (class in Persistence)
│   │   └── AIMessage.cs                          # adds SenderUserKey
│   ├── Projects/
│   │   ├── AIProject.cs                          # adds ContextAddedBy
│   │   ├── AIProjectShare.cs                     # new: project share record
│   │   ├── IAIProjectShareService.cs             # share, list, revoke, leave, stop, transfer
│   │   └── AIProjectShareCreatedNotification.cs  # new: seam for the email
│   └── AIAttachedResource.cs                     # adds AddedByUserKey
├── Umbraco.AI.Agent.Conversations.Persistence/   # entities, repositories; Contexts column reader
├── Umbraco.AI.Agent.Conversations.Persistence.SqlServer/Migrations/
│   └── UmbracoAIConversations_Collaboration      # one migration, both providers
├── Umbraco.AI.Agent.Conversations.Persistence.Sqlite/Migrations/
│   └── UmbracoAIConversations_Collaboration
└── Umbraco.AI.Agent.Conversations.Web/Api/Management/
    ├── Conversations/
    │   ├── Models/ConversationResponseModel.cs   # adds contextAttributions, resource addedBy
    │   └── Controllers/
    │       ├── LeaveConversationController.cs        # DELETE {id}/shares/me
    │       ├── StopSharingConversationController.cs  # DELETE {id}/shares
    │       ├── TransferConversationOwnerController.cs # PUT {id}/owner
    │       └── …                                     # changed: member access where allowed
    └── Projects/
        ├── Models/ProjectResponseModel.cs        # adds contextAttributions, resource addedBy
        └── Controllers/
            ├── ShareProjectController.cs         # POST {id}/shares
            ├── GetProjectSharesController.cs     # GET {id}/shares
            ├── RevokeProjectShareController.cs   # DELETE {id}/shares/{userKey}
            ├── StopSharingProjectController.cs   # DELETE {id}/shares
            ├── LeaveProjectController.cs         # DELETE {id}/shares/me
            ├── TransferProjectOwnerController.cs # PUT {id}/owner
            └── SharedWithMeProjectsController.cs # GET shared-with-me
```

**Server: Workspace**

```text
Umbraco.AI.Agent.Copilot.Workspace/src/Umbraco.AI.Agent.Copilot.Workspace.Web/
├── Hubs/
│   ├── CopilotWorkspaceHub.cs                    # Watch(), Typing(), Queue(), Unqueue(), Defer()
│   ├── CopilotWorkspaceHubRoutes.cs              # maps the hub via UmbracoPipelineFilter
│   ├── CopilotWorkspaceHubOrigin.cs              # refuses another site's page
│   ├── CopilotWorkspaceHubAccess.cs              # who the hub serves
│   ├── CopilotWorkspaceHubConnections.cs         # user key -> connections, watched chat
│   ├── CopilotWorkspaceHubMembers.cs             # may this user be sent this chat's events
│   ├── CopilotWorkspaceHubBroadcaster.cs         # sends to members' connections, never waits
│   ├── CopilotWorkspaceHubOutbox.cs              # one connection's waiting messages, in order
│   ├── CopilotWorkspaceRunRelay.cs               # copies a reply's events to watchers
│   ├── CopilotWorkspaceLiveRun.cs                # what of a run others may see
│   ├── CopilotWorkspaceQueues.cs                 # in-memory queue copy per chat, whose turn
│   ├── CopilotWorkspaceTypingThrottle.cs         # one typing signal a second per user
│   ├── CopilotWorkspaceHubListHandler.cs         # tells members their lists changed
│   ├── CopilotWorkspaceHubAudienceHandler.cs     # who to tell before access is taken away
│   └── CopilotWorkspaceHubSignOutHandler.cs      # closes connections on sign out
└── Api/Management/Stream/Controllers/
    └── StreamConversationAGUIController.cs       # changed: access check, run lock, relay
```

**Backoffice: chat library** (`Umbraco.AI.Agent.UI`)

```text
Umbraco.AI.Agent.UI/src/Umbraco.AI.Agent.UI/Client/src/chat/
├── types/                                        # UaiChatMessage: sender; UaiQueuedMessage
├── components/message.element.ts                 # changed: sender name, other-person colour
├── components/queued-message.element.ts          # new: greyed pending message, delete
├── components/typing-indicator.element.ts        # new: "Sam is typing…"
├── components/chat.element.ts                    # changed: send queues while another runs
└── services/run.controller.ts                    # changed: observeRun() applies outside events
```

**Backoffice: Workspace** (`Umbraco.AI.Agent.Copilot.Workspace.Web.StaticAssets`)

```text
Client/src/
├── hub/
│   ├── copilot-workspace-hub.context.ts          # one connection per tab, bearer token
│   ├── collaborative-watch.controller.ts         # hub events -> chat, typing, refetch
│   └── collaborative-queue.controller.ts         # holds this tab's queue; runs on yourTurn
├── share/
│   ├── share.entity.ts                           # new: uai:share entity type
│   ├── share-list.element.ts                     # changed: row buttons from entity actions
│   └── entity-actions/                           # make owner (crown), remove
├── conversation/
│   ├── modal/share-picker-modal.element.ts       # changed: access + "includes" fields
│   ├── workspace/context-panel/…                 # changed: members, leave, stop sharing
│   ├── entity-actions/leave.action.ts            # new
│   └── message-mapper.ts                         # changed: maps senderUserKey to sender
├── project/
│   ├── workspace/…                               # changed: "Shared with" box, right column
│   └── entity-actions/leave-project.action.ts    # new
└── sidebar/sidebar.context.ts                    # changed: applies projectChanged live
```

- **Events:** `AIConversationShareCreatedNotification` now fires for Collaborative too; new
  `AIProjectShareCreatedNotification`; `AIConversationSavedNotification` gains a handler.
- **Cache:** none. Access is read per request; a member's verdict for one second. The hub's queue copy
  is in memory and rebuilt by the tabs.

Not touched: Deploy and uSync (conversations are runtime data, not synced), the AI audit trail
(sharing isn't an AI operation), search indexing (not indexed), the sidebar Copilot (uses the
chat library's new parts only when it opts in).

## Data model

![Tables this feature changes](./diagrams/data-model.svg)

One migration, `UmbracoAIConversations_Collaboration`, for SQL Server and SQLite. Tables are
`umbracoAIConversations<Name>`; the new tables are `ProjectShare` and `UserState` (a person's own
pin and archive of a chat; existing pins move to it, and `Conversation.IsPinned` is dropped). All new columns allow nulls,
so existing rows need no backfill: a missing sender or contributor means the owner. The
`ContextIds` column on `Conversation` and `Project` is renamed to `Contexts` and widened to
unlimited length (`nvarchar(max)` on SQL Server; SQLite has no length limit); only the JSON
inside changes for new writes, and old rows are read as they are.

SQL Server and SQLite both support the filtered unique index (`WHERE DateRevoked IS NULL`) the
conversation share table already uses. The run lock's conditional update is a single
`ExecuteUpdateAsync` with a `WHERE` on the lock columns, which both providers run atomically.
