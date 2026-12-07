# Architecture: Collaborative conversations

Collaborative is a third mode on the existing share. A member's message goes through today's
AG-UI SSE endpoint as that member; the server copies every AG-UI event from the run to a new
SignalR hub, which pushes it to the other members' open tabs. A message sent while another reply
runs waits in a queue, and the sender's own tab runs it when its turn comes.

![Two members send at once: one runs, the other queues](./diagrams/collaborative-run.svg)

> [!IMPORTANT]
> **3 guesses need your OK.**
>
> 1. A tab that opens a chat mid-reply shows "Sam's reply is running…" instead of the partial
>    text, and shows the full reply when it finishes.\
>    *If not:* the server buffers each run's events and replays them, which only works when the
>    tab and the run are on the same server.
> 2. A queued message only runs while its sender has the backoffice open. If they've gone when
>    their turn comes, it waits and the messages behind it go first; it runs once they're back
>    and the chat is free.\
>    *If not:* it's dropped, and the sender sees it as "not sent" next time.
> 3. A run lock older than 10 minutes counts as stale, and so does a turn handed to a sender
>    whose tab doesn't start it within 30 seconds.\
>    *If not:* other timings.

## Decisions

- **Collaborative is a new `AIConversationShareScopeMode` value (`Collaborative = 2`)** on the
  existing `umbracoAIConversationsShare` table, not a separate members table. One list of who
  has access, one picker, one revoke path. The stored values don't change; the share picker only
  relabels them (SPEC).
- **Projects get their own share table**, with Live and Collaborative only. Snapshot needs one
  cutoff message, and a project has many chats.
- **Access goes through a new `IAIConversationAccessService`**, which returns `Owner`,
  `Collaborator`, `Viewer` or `None`. Each write states the level it needs. Rejected: widening
  `GetConversationAsync`'s owner check, for the reason the shipped share's decision 1 gives
  (every write path would inherit the wider check by accident).
- **The stream endpoint stays plain AG-UI.** `POST …/stream-agui` still takes a
  `RunAgentInput` (`AGUIRunRequest`) and returns AG-UI events, with no new request fields. The
  sender comes from authentication. A queued message runs by being sent as the run's new user
  message, with its queue id as the AG-UI message id, so the server recognises it without an
  extra field. The sender's name travels in AG-UI's own `name` field on user messages
  (`AGUIMessage.Name`). Refusals before the stream starts stay HTTP statuses (403, 404, 409), as
  the endpoint already does; anything after the stream starts is a `RUN_ERROR` event.
- **SSE stays for the sender; SignalR only fans out to other members.** Rejected: moving all
  chat to SignalR. Runs need the sender's own HTTP request (tools, content and media lookups and
  agent limits all read the acting user from it), the sidebar Copilot shares the same chat
  library, AG-UI is request plus SSE, and chats nobody shares shouldn't depend on SignalR.
- **Our own hub, `CopilotWorkspaceHub`**, not core's server-events hub: core's `ServerEvent`
  has no payload. The hub's `aguiEvent` carries the AG-UI event JSON unchanged, so a watching
  tab feeds it through the same AG-UI event handling (`AgentClientCallbacks`) as the sender's
  tab. Typing, the queue, members and list changes are hub messages of their own, never AG-UI
  events, so the AG-UI stream stays to the spec.
- **The hub keeps its own map of user key to connections**, the same shape as core's
  `UserConnectionManager`, plus which chat each connection is watching. Reply text goes only to
  connections watching that chat; list changes go to all of a member's connections. Rejected:
  SignalR groups (stale after a revoke) and a global `IUserIdProvider` (would change core's hubs
  too).
- **A load-balanced backoffice needs a SignalR backplane** for live updates to reach members on
  another server. Without one, those members catch up when they reopen the chat or reconnect.
- **One run at a time, with a queue.** A lock on the conversation row (`ActiveRunUserKey`,
  `ActiveRunStartedAt`) says a run is in progress; it's taken with a conditional update, so it
  holds across servers. A send while the lock is held returns 409, and the sender's tab puts the
  message in the queue (`umbracoAIConversationsQueuedMessage`) instead. When a run ends, the
  server releases the lock and hands the turn to the oldest queued message whose sender is
  connected (`yourTurn` to that sender's tabs). Their tab sends it to `stream-agui`, which takes
  the lock and removes the queue row in one transaction. The sender's tab has to start the run,
  because frontend tools and approvals live in their browser. A queued message isn't a message
  yet: it gets its `Sequence` when it runs, so the saved history is always in the order replies
  actually ran.
- **The database is the one copy of the message list; tabs reconcile to it.** Messages keep
  the AG-UI message id the sender's tab gave them (`AIMessage.Id`), so a streamed copy and a
  fetched copy match by id. Every hub `aguiEvent` carries its `runId` and a per-run `seq`. A tab
  that misses a `seq`, reconnects, or gets `runFinished` refetches the messages and replaces its
  streamed copy, by id. `Watch` returns the active run and the queue, so a tab that opens a chat
  starts from the same state as everyone else.
- **New chats in a shared project appear at once.** A chat exists once its first message is
  saved. `AIConversationSavedNotification` (already published) is handled by the fan-out, which
  sends `projectChanged: conversationAdded` with the chat's summary to every project member's
  connections. Their sidebar adds it without a reload. A tab that was offline gets it when it
  refetches its lists on reconnect.
- **The member list is read once when a run starts.** Someone removed mid-run still gets the
  rest of that one reply.
- **Watchers never run anything.** A watching tab applies the copied AG-UI events read-only. It
  never runs frontend tools or answers approval prompts; those reach only the sender, on their
  SSE response.
- **Every run is the sender's run, MCP included.** The MCP client work must look up its
  connection by the acting backoffice user, never by the conversation or project owner. This
  feature adds nothing to MCP itself; it's a rule that feature has to meet.
- **Who attached a context moves to child tables** (`…ConversationContext`, `…ProjectContext`),
  the same shape as resources, so contexts and resources follow one rule. `AIConversation` and
  `AIProject` gain `Contexts` (`AIAttachedContext`: `ContextId`, `AddedByUserKey`). The old
  `ContextIds` stays, marked `[Obsolete("Use Contexts instead. Will be removed in v20.")]`, and
  reads and writes through `Contexts`. Rejected: a JSON attribution column beside `ContextIds`,
  which would have to be kept in step by hand.
- **The sender is stored on each user message** (`SenderUserKey`); resources and contexts store
  `AddedByUserKey`. Rows from before this feature have none, and count as the owner's.
- **A new owner is set by changing `UserKey`.** The old owner gets a Collaborative share row;
  the new owner's share row is revoked, since the owner needs none. In the same transaction,
  every null `SenderUserKey` and `AddedByUserKey` is filled with the old owner's key, so "null
  means the owner" never moves old messages onto the new owner.
- **Stop sharing revokes every share row** on the chat or project, through the existing
  soft-revoke, and sends `accessRemoved` to every member. Queued messages from members are
  deleted.
- **Leaving revokes your own share row** the same way, so the audit trail stays. Your queued
  messages are deleted.
- **A chat in a collaborative project has no share rows of its own.** Access comes from the
  project's share. Whoever starts the chat owns it.
- **Member rows are entities with entity actions.** Each row in "Shared with" is a
  `uai:share` entity, and Make owner, Change access and Remove are ordinary entity actions
  (`UmbEntityActionBase`) with conditions, not buttons wired into the list. The list component
  stays a plain list-plus-picker with no knowledge of what its rows mean.
- **Handing over uses core's user picker.** The owner's "Hand over…" opens
  `UMB_USER_PICKER_MODAL` with `multiple: false` and a `pickableFilter` that allows only active
  Collaborative members. No custom "choose an owner" list.
- **The email reuses `AIConversationShareCreatedNotification`** and its handler, with wording
  for Collaborative. Projects get an equivalent `AIProjectShareCreatedNotification`.
- **Every hub method re-checks access** (`Watch`, `Typing`), and the fan-out re-reads the
  member list per run, so a revoked user's connection never gets later events. The hub takes the
  backoffice bearer token the same way core's hubs do. Copied events reach watchers' browsers
  through the same sanitising markdown renderer the sender uses; a tool result in them discloses
  no more than the saved message already does.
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
│   │   ├── AIConversation.cs                     # adds Contexts; ContextIds obsolete
│   │   ├── AIConversationShareScopeMode.cs       # adds Collaborative = 2
│   │   ├── AIConversationShareService.cs         # leave, stop sharing, transfer owner
│   │   ├── AIConversationRunCoordinator.cs       # run lock, queue, whose turn is next
│   │   ├── AIQueuedMessage.cs                    # new: a message waiting for its turn
│   │   └── AIMessage.cs                          # adds SenderUserKey
│   ├── Projects/
│   │   ├── AIProject.cs                          # adds Contexts; ContextIds obsolete
│   │   ├── AIProjectShare.cs                     # new: project share record
│   │   ├── IAIProjectShareService.cs             # share, list, revoke, leave, stop, transfer
│   │   └── AIProjectShareCreatedNotification.cs  # new: seam for the email
│   ├── AIAttachedContext.cs                      # new: ContextId + AddedByUserKey
│   └── AIAttachedResource.cs                     # adds AddedByUserKey
├── Umbraco.AI.Agent.Conversations.Persistence/   # entities, repositories for the above
├── Umbraco.AI.Agent.Conversations.Persistence.SqlServer/Migrations/
│   └── UmbracoAIConversations_Collaboration      # one migration, both providers
├── Umbraco.AI.Agent.Conversations.Persistence.Sqlite/Migrations/
│   └── UmbracoAIConversations_Collaboration
└── Umbraco.AI.Agent.Conversations.Web/Api/Management/
    ├── Conversations/Controllers/
    │   ├── LeaveConversationController.cs        # DELETE {id}/shares/me
    │   ├── StopSharingConversationController.cs  # DELETE {id}/shares
    │   ├── UpdateConversationAttachmentsController.cs # PUT {id}/attachments, members too
    │   ├── TransferConversationOwnerController.cs # PUT {id}/owner
    │   ├── QueueConversationMessageController.cs # POST {id}/queue
    │   ├── DeleteQueuedMessageController.cs      # DELETE {id}/queue/{queuedId}
    │   └── ConversationMessagesController.cs     # changed: members can read
    └── Projects/Controllers/
        ├── ShareProjectController.cs             # POST {id}/shares
        ├── GetProjectSharesController.cs         # GET {id}/shares
        ├── RevokeProjectShareController.cs       # DELETE {id}/shares/{userKey}
        ├── StopSharingProjectController.cs       # DELETE {id}/shares
        ├── LeaveProjectController.cs             # DELETE {id}/shares/me
        ├── UpdateProjectAttachmentsController.cs # PUT {id}/attachments, members too
        ├── TransferProjectOwnerController.cs     # PUT {id}/owner
        └── SharedWithMeProjectsController.cs     # GET shared-with-me
```

**Server: Workspace**

```text
Umbraco.AI.Agent.Copilot.Workspace/src/Umbraco.AI.Agent.Copilot.Workspace.Web/
├── Hubs/
│   ├── CopilotWorkspaceHub.cs                    # Watch(), Typing(); section policy
│   ├── CopilotWorkspaceHubConnections.cs         # user key -> connections, watched chat
│   ├── CopilotWorkspaceHubRoutes.cs              # maps the hub via UmbracoPipelineFilter
│   ├── ConversationEventFanOut.cs                # AG-UI events, queue, turn, list changes
│   └── ConversationSavedFanOutHandler.cs         # new chat in a shared project -> members
└── Api/Management/Stream/Controllers/
    └── StreamConversationAGUIController.cs       # changed: access, lock/dequeue, fan-out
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
│   └── collaborative-watch.controller.ts         # hub events -> chat, queue, typing, refetch
├── share/
│   ├── share.entity.ts                           # new: uai:share entity type
│   └── entity-actions/                           # make owner, change access, remove
├── conversation/
│   ├── modal/share-picker-modal.element.ts       # changed: access + "includes" fields
│   ├── workspace/context-panel/…                 # changed: members, leave, stop sharing
│   ├── entity-actions/leave.action.ts            # new
│   └── message-mapper.ts                         # changed: maps senderUserKey to sender
├── project/
│   ├── workspace/…                               # changed: "Shared with" property
│   └── entity-actions/leave-project.action.ts    # new
└── sidebar/sidebar.context.ts                    # changed: applies projectChanged live
```

- **Events:** `AIConversationShareCreatedNotification` now fires for Collaborative too; new
  `AIProjectShareCreatedNotification`; `AIConversationSavedNotification` gains a handler.
- **Cache:** none. Access is read per request; the member list per run.

Not touched: Deploy and uSync (conversations are runtime data, not synced), the AI audit trail
(sharing isn't an AI operation), search indexing (not indexed), the sidebar Copilot (uses the
chat library's new parts only when it opts in).

## Data model

![Tables this feature changes](./diagrams/data-model.svg)

One migration, `UmbracoAIConversations_Collaboration`, for SQL Server and SQLite. Tables are
`umbracoAIConversations<Name>`; the new ones are `ProjectShare`, `ConversationContext`,
`ProjectContext` and `QueuedMessage`. The migration moves each row's `ContextIds` JSON into the
new context tables, keeping the order as `SortOrder`, then drops the column. All new columns
allow nulls, so existing rows need no backfill: a null sender or contributor means the owner.

SQL Server and SQLite both support the filtered unique index (`WHERE DateRevoked IS NULL`) the
conversation share table already uses. The run lock's conditional update is a single
`ExecuteUpdateAsync` with a `WHERE` on the lock columns, which both providers run atomically.
Taking the lock and deleting the queue row share one transaction.
