# Architecture: Collaborative conversations

Collaborative is a third mode on the existing share. A member's message goes through today's
SSE endpoint as that member; the server copies every AG-UI event from the run to a new SignalR
hub, which pushes it to the other members' open tabs.

![A member sends a message while another watches](./diagrams/collaborative-run.svg)

> [!IMPORTANT]
> **5 guesses need your OK.**
>
> 1. We add our own hub, `CopilotWorkspaceHub`, rather than using core's server-events hub.
>    Core's `ServerEvent` has no payload, so it can't carry reply text.\
>    *If not:* signal "chat changed" over core's hub and refetch, and drop live streaming
>    (brief guess 7).
> 2. Projects get their own share table, with Live and Collaborative only. Snapshot needs one
>    cutoff message, and a project has many chats.\
>    *If not:* project Snapshot freezes each chat at share time, a cutoff per chat.
> 3. Who attached a context is a new JSON column, `ContextAttributions`, beside the existing
>    `ContextIds` list. `ContextIds` stays as it is.\
>    *If not:* contexts move to a child table, which changes the public `AIConversation` and
>    `AIProject` models.
> 4. "One reply at a time" is a lock on the conversation row (`ActiveRunUserKey`,
>    `ActiveRunStartedAt`), taken with a conditional update. A lock older than 10 minutes counts
>    as stale.\
>    *If not:* an in-memory lock, which only works on a single server.
> 5. A load-balanced backoffice needs a SignalR backplane for live updates to reach members on
>    another server. Without one, those members see new messages when they reopen the chat.\
>    *If not:* add a polling fallback while a run is in progress.

## Decisions

- **Collaborative is a new `AIConversationShareScopeMode` value (`Collaborative = 2`)** on the
  existing `umbracoAIConversationsShare` table, not a separate members table. One list of who
  has access, one picker, one revoke path.
- **Access goes through a new `IAIConversationAccessService`**, which returns `Owner`,
  `Collaborator`, `Viewer` or `None`. Each write states the level it needs. Rejected: widening
  `GetConversationAsync`'s owner check, for the reason the shipped share's decision 1 gives
  (every write path would inherit the wider check by accident).
- **SSE stays for the sender; SignalR only fans out to other members.** Rejected: moving all
  chat to SignalR. Runs need the sender's own HTTP request (tools, content and media lookups and
  agent limits all read the acting user from it), the sidebar Copilot shares the same chat
  library, AG-UI is request plus SSE, and chats nobody shares shouldn't depend on SignalR.
- **The hub keeps its own map of user key to connections**, the same shape as core's
  `UserConnectionManager`, plus which chat each connection is watching. Reply text goes only to
  connections watching that chat; list changes go to all of a member's connections. Rejected: SignalR groups (stale
  after a revoke) and a global `IUserIdProvider` (would change core's hubs too).
- **The member list is read once when a run starts.** Someone removed mid-run still gets the
  rest of that one reply.
- **Watchers never run anything.** A watching tab applies the copied AG-UI events read-only. It
  never runs frontend tools or answers approval prompts; those reach only the sender, on their
  SSE response.
- **Every run is the sender's run, MCP included.** The MCP client work must look up its
  connection by the acting backoffice user, never by the conversation or project owner. This
  feature adds nothing to MCP itself; it's a rule that feature has to meet.
- **The sender is stored on each user message** (`SenderUserKey`). Messages from before this
  feature have none, and count as the owner's.
- **A new owner is set by changing `UserKey`.** The old owner gets a Collaborative share row;
  the new owner's share row is revoked, since the owner needs none. In the same transaction,
  every null `SenderUserKey`, `AddedByUserKey` and missing attribution is filled with the old
  owner's key, so "null means the owner" never moves old messages onto the new owner.
- **Leaving revokes your own share row**, through the existing soft-revoke, so the audit trail
  stays.
- **A chat in a collaborative project has no share rows of its own.** Access comes from the
  project's share. Whoever starts the chat owns it.
- **The email reuses `AIConversationShareCreatedNotification`** and its handler, with wording
  for Collaborative. Projects get an equivalent `AIProjectShareCreatedNotification`.
- **Every hub method re-checks access** (`Watch`, `Typing`), and the fan-out re-reads the
  member list per run, so a revoked user's connection never gets later events. The hub takes the
  backoffice bearer token the same way core's hubs do. Copied events reach watchers' browsers
  through the same sanitising markdown renderer the sender uses; a tool result in them discloses
  no more than the saved message already does.
- **Sender name and colour live in the shared chat library** (`Umbraco.AI.Agent.UI`), as
  optional fields on `UaiChatMessage`, so the sidebar Copilot is unaffected until it sets them.

## What changes

**Server: Conversations**

```text
Umbraco.AI.Agent.Copilot.Workspace/src/
├── Umbraco.AI.Agent.Conversations.Core/
│   ├── Access/
│   │   ├── AIConversationAccessLevel.cs          # Owner, Collaborator, Viewer, None
│   │   └── IAIConversationAccessService.cs       # resolves access for a chat or project
│   ├── Conversations/
│   │   ├── AIConversationShareScopeMode.cs       # adds Collaborative = 2
│   │   ├── AIConversationShareService.cs         # leave, transfer owner, Collaborative mode
│   │   ├── AIConversationRunLock.cs              # claim and release the one-run lock
│   │   └── AIMessage.cs                          # adds SenderUserKey
│   ├── Projects/
│   │   ├── AIProjectShare.cs                     # new: project share record
│   │   ├── IAIProjectShareService.cs             # share, list, revoke, leave, transfer
│   │   └── AIProjectShareCreatedNotification.cs  # new: seam for the email
│   └── AIAttachedResource.cs                     # adds AddedByUserKey
├── Umbraco.AI.Agent.Conversations.Persistence/   # entities, repositories for the above
├── Umbraco.AI.Agent.Conversations.Persistence.SqlServer/Migrations/
│   └── UmbracoAIConversations_Collaboration      # one migration, both providers
├── Umbraco.AI.Agent.Conversations.Persistence.Sqlite/Migrations/
│   └── UmbracoAIConversations_Collaboration
└── Umbraco.AI.Agent.Conversations.Web/Api/Management/
    ├── Conversations/Controllers/
    │   ├── LeaveConversationController.cs        # DELETE {id}/shares/me
    │   ├── UpdateConversationAttachmentsController.cs # PUT {id}/attachments, members too
    │   ├── TransferConversationOwnerController.cs # PUT {id}/owner
    │   └── ConversationMessagesController.cs     # changed: members can read
    └── Projects/Controllers/
        ├── ShareProjectController.cs             # POST {id}/shares
        ├── GetProjectSharesController.cs         # GET {id}/shares
        ├── RevokeProjectShareController.cs       # DELETE {id}/shares/{userKey}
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
│   ├── CopilotWorkspaceHubConnections.cs         # user key -> connection ids, per server
│   ├── CopilotWorkspaceHubRoutes.cs              # maps the hub via UmbracoPipelineFilter
│   └── ConversationEventFanOut.cs                # copies AG-UI events to members
└── Api/Management/Stream/Controllers/
    └── StreamConversationAGUIController.cs       # changed: access check, run lock, fan-out
```

**Backoffice: chat library** (`Umbraco.AI.Agent.UI`)

```text
Umbraco.AI.Agent.UI/src/Umbraco.AI.Agent.UI/Client/src/chat/
├── types/                                        # UaiChatMessage: sender {name, isCurrentUser}
├── components/message.element.ts                 # changed: sender name, other-person colour
├── components/typing-indicator.element.ts        # new: "Sam is typing…"
├── components/chat.element.ts                    # changed: composer locked while another runs
└── services/run.controller.ts                    # changed: observeRun() applies outside events
```

**Backoffice: Workspace** (`Umbraco.AI.Agent.Copilot.Workspace.Web.StaticAssets`)

```text
Client/src/
├── hub/
│   ├── copilot-workspace-hub.context.ts          # one connection per tab, bearer token
│   └── collaborative-watch.controller.ts         # hub events -> chat, typing, refetch
├── conversation/
│   ├── modal/share-picker-modal.element.ts       # changed: Collaborative option
│   ├── workspace/context-panel/…                 # changed: members, leave, make owner
│   └── message-mapper.ts                         # changed: maps senderUserKey to sender
├── project/
│   ├── workspace/…                               # changed: "Shared with" section
│   └── entity-actions/leave-project.action.ts    # new
└── conversation/entity-actions/leave.action.ts   # new
```

- **Events:** `AIConversationShareCreatedNotification` now fires for Collaborative too; new
  `AIProjectShareCreatedNotification`.
- **Cache:** none. Access is read per request; the member list per run.

Not touched: Deploy and uSync (conversations are runtime data, not synced), the AI audit trail
(sharing isn't an AI operation), search indexing (not indexed), the sidebar Copilot (uses the
chat library's new fields only when it sets them).

## Data model

![Tables this feature changes](./diagrams/data-model.svg)

One migration, `UmbracoAIConversations_Collaboration`, for SQL Server and SQLite. Tables are
`umbracoAIConversations<Name>`; the new one is `umbracoAIConversationsProjectShare`. All new
columns allow nulls, so existing rows need no backfill: a null sender, contributor or
attribution means the owner.

SQL Server and SQLite both support the filtered unique index (`WHERE DateRevoked IS NULL`) the
conversation share table already uses. The run lock's conditional update is a single
`ExecuteUpdateAsync` with a `WHERE` on the lock columns, which both providers run atomically.
