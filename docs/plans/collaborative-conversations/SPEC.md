# Spec: Collaborative conversations

## Endpoints

Base path: `/umbraco/ai/management/api/v1`. Every route keeps today's section policy (Copilot
Workspace access). "Member" means an active Collaborative share on the chat, or on its project.
There's no limit on how many people a chat or project is shared with.

**Changed: `POST /conversations/{id}/shares`** `{ recipientUserKeys, scopeMode }`, `scopeMode` now also
`"Collaborative"`
- **200** `ConversationShareResponseModel[]`
- **400** a user key that isn't a backoffice user
- **404** not the owner

**Changed: `GET /conversations/{id}/shared-view`** adds `access` (`"Collaborator"` or
`"Viewer"`) and, per message, `senderUserKey` and `senderName`. A Collaborative share has no
cutoff.

**Changed: `GET /conversations/{id}/messages`** now also for members. Each message adds
`senderUserKey`, `senderName` and `aguiMessageId` (all null on assistant and tool messages).
Messages are in
`Sequence` order, the order replies ran.

**Changed: `POST /conversations/{id}/stream-agui`** now also for members. The request is still
a standard AG-UI `RunAgentInput`; nothing is added to it. A queued message is sent here like
any other when its turn comes. From its messages a run accepts only new user messages, and results
for the caller's own frontend tool calls that are still waiting for one; everything else is ignored.
- **200** `text/event-stream`, AG-UI events as today, run as the caller. User messages in
  `MESSAGES_SNAPSHOT` carry the sender's name in AG-UI's `name` field.
- **400** nothing to reply to: nothing in the request is accepted, and no turn is waiting for the
  caller's reply. Nothing changes
- **403** the caller can't use the chat's agent (agent user group limit), or `resume` answers an
  approval that isn't an open request of theirs (not stored, another person's, or already answered)
- **404** not the owner or a member
- **409** `{ activeRunUserKey, activeRunUserName }` another reply is running

**Changed: `DELETE /conversations/{id}/messages/after-last-user`** for the owner, or the member
who sent the last user message. **403** for anyone else; **409** while a reply runs. The last user
message is the last one a person sent: approval requests and answers after it are deleted too.

**Changed: `GET /conversations/{id}`** and the project equivalent add `contextAttributions`
(`contextId`, `addedByUserKey`, `addedByName`) and, per resource, `addedByUserKey` and
`addedByName`. `contextIds` and `resources` are unchanged.

Every conversation response also adds `access` (`"Owner"`, `"Collaborator"` or `"Viewer"`;
`"None"` only after handing over and leaving) and `isStandingIn` (true for a project's owner in
the starter's place, who can't hand over or move the chat). `isPinned` and `hasActiveShares` are
false unless `access` is `"Owner"`, and `projectId` is null for a caller with no access to the
project.

**New: `PUT /conversations/{id}/attachments`** `{ contextIds, resources }`, the full lists in
today's shapes; the server records who added each new item
- **200** `ConversationResponseModel`
- **403** the change removes an item someone else added, and the caller isn't the owner
- **404** not the owner or a member

**New: `DELETE /conversations/{id}/shares/me`** leave
- **204** left
- **400** the caller is the owner (they hand over first)
- **404** no active share

**New: `DELETE /conversations/{id}/shares`** stop sharing: revokes every share; the owner stays
- **204** stopped
- **404** not the owner

**New: `PUT /conversations/{id}/owner`** `{ userKey, leave }`
- **200** `ConversationResponseModel`
- **400** `userKey` isn't an active Collaborative member
- **404** not the owner

**New: project sharing**, same shapes as the conversation routes above, under
`/projects/{id}`: `POST shares`, `GET shares`, `DELETE shares/{userKey}`, `DELETE shares`,
`DELETE shares/me`, `PUT owner`, `PUT attachments`. `scopeMode` is `"Live"` or
`"Collaborative"`; `"Snapshot"` is **400**.

**New: `GET /projects/shared-with-me`** `?skip&take`
- **200** `PagedViewModel<SharedProjectResponseModel>` (`id`, `name`, `ownerName`, `scopeMode`)

**Changed: `GET /conversations`** also returns chats in projects shared with the caller, with
`access: "Collaborator"` or `"Viewer"`. A project Viewer opens those chats read-only through
`shared-view`, which accepts a project share as well as a share on the chat.

**Changed: `GET /projects/{id}`** now also for people the project is shared with, instructions
included, with `access`.

### Hub

Path `/umbraco/ai/copilot-workspace-hub`, SignalR, backoffice bearer token, same section policy.
These are hub messages, not AG-UI events; the only AG-UI content on the hub is the event
inside `aguiEvent`: a copy limited to the safe event types, with private parts removed. The hub's queue is a copy of what members' tabs hold, kept in memory.

```csharp
// browser -> server
Task<WatchState> Watch(Guid conversationId);  // member check; this connection gets reply text
Task Unwatch(Guid conversationId);
Task Typing(Guid conversationId);             // member check; fans out to other members
Task Queue(Guid conversationId, QueuedMessage item); // member check; adds to the shared queue
Task Unqueue(Guid conversationId, Guid itemId);      // own items only

// QueuedMessage: { id, senderUserKey, senderName, content, dateQueued }  (server fills sender)
// WatchState: { activeRun: { runId, senderUserKey, senderName } | null, queue: QueuedMessage[] }

// server -> browser
typing({ conversationId, userKey, userName })
runStarted({ conversationId, runId, senderUserKey, senderName })
aguiEvent({ conversationId, runId, seq, event })   // only to connections watching the chat
runFinished({ conversationId, runId, failed })
queueChanged({ conversationId, queue })            // the whole queue, oldest first
yourTurn({ conversationId, itemId })               // only to the sender's connections
conversationChanged({ conversationId, change })    // "archive" | "attachments" | "members" | "project" | "title" | "deleted"
projectChanged({ projectId, change, conversation? }) // "attachments" | "conversationAdded" | "members" | "title" | "deleted"
accessRemoved({ conversationId?, projectId? })     // you can no longer open it
```

Events go to the owner and collaborators, checked when each is sent. A tab reads the chat or project
again, and its lists.

| `change` | Sent when |
|----------|-----------|
| `archive` | The chat is archived or restored for everyone. A personal archive or pin sends nothing to anyone |
| `project` | The chat moved into, out of or between projects, and you could already write in it |
| `title` | The chat or the project is renamed |
| `attachments` | The chat's or the project's contexts or resources changed |

A move sends one event per person: `conversationAdded` (with the new project's id) to those who can
now write in the chat and couldn't before, `conversationChanged: project` to those who could already
write in it and can still read it, and `accessRemoved` with the chat's id to those who can't open it
any more. A direct share stays with the chat. An archived chat that moves is added to nobody's list.

## Rules

- **R1** Only the owner adds, removes or changes the access of a share, on a chat or a project.
- **R2** A Collaborative member can send messages, add contexts and resources, and remove only
  the ones they added. The owner can remove any.
- **R3** Every run uses the sender's identity: their agent limits, tool permissions, content and
  media read rights, and their MCP access: their own sign-in, or a server's shared sign-in if
  their user group is allowed. Nothing runs as the owner on a member's behalf.
- **R4** Content and media resources a sender can't browse are left out of their run, silently,
  as today. This holds whoever attached them, the owner's runs included.
- **R20** A project Viewer reads every chat in the project, new messages included, and the project
  itself, and changes nothing.
- **R21** A chat in a project stays with the project. When the person who started it is no longer
  a Collaborator there (left, removed, or the owner stopped sharing), they lose that chat like the
  rest of the project, unless they are a project Viewer, who reads it (R20). It keeps their name,
  and members carry on using it. Added back as a Collaborator, they are its owner again, with
  nothing to accept. While they are away the project's owner can do what a chat's owner can
  (rename, archive, delete, pick the agent, remove attachments), except hand it over or move it
  out of the project.
- **R22** Sharing a project warns that everyone added sees every chat in it, old ones included.
- **R23** Chats are listed by last activity: the newest message first, or the created date for a
  chat with no messages. Renaming doesn't move a chat. The sidebar shows a project's first 10
  chats, then "Load more" adds 10 at a time. A chat moved by someone else's message doesn't shift
  the list while the pointer is over it or focus is in it. The chat that is open always shows,
  even when it isn't among those loaded.
- **R24** "About you" memory is private to the person it is about, in the saved chat too: others see
  that something was remembered, not what. Held memory text shows only to people who can change that
  memory, the chat's owner included. Someone added only to a chat in a project runs without the
  project's instructions, attachments and memory. One person's stored tool approvals never apply to
  another's run. Files uploaded to a chat open for everyone who can read it, and for nobody else.
  - Everything in a shared chat is open to everyone in it; resources and tools are what is limited
    per person. What a run pulls into the chat is the responsibility of whoever let the others in.
  - In a chat someone else can write in (a Collaborator, a Collaborative project, a project owner,
    or the sender isn't the owner), a run loads no personal notes saved earlier. It can still save
    to "about you", and the agent keeps seeing its own saves in the chat. To forget or change an
    earlier note, the agent points to "Your AI memory" in the user profile.
  - Private chats and chats shared for viewing only (Live, Snapshot) load notes as usual. If it
    can't be told who can write, the "about you" notes aren't loaded.
- **R25** Pins are personal: pinning a chat changes nothing for anyone else, whatever their role.
- **R26** Archiving a chat asks who it's for. Its owner, while others can see the chat, chooses "Just
  me" (preselected) or "Everyone". Anyone else archives it for themselves only, with no question,
  and the owner of a chat nobody else can see archives it with no question, as today. Archived just for you: it leaves your lists and
  sits in your Archived, others are unaffected, and new messages don't bring it back. Archived for
  everyone: it sits in everyone's Archived, and only its owner can restore it for all. The project's
  owner standing in (R21) has the owner's choice. Chats archived before this feature count as
  archived for everyone.
- **R27** A waiting approval stays open when somebody else posts. They get their answer, and the
  request stays in the chat marked as waiting for the person who asked. Only that person can approve
  or deny it, and nothing runs until they do. If they send a new message instead of answering, it is
  cancelled, as in private chats. A message they queued before they saw the request is not that: it
  is held until they answer (R7). If they lose access to the chat it can't be approved any more. The
  model is told the action is still waiting, and one approval never runs an action twice. If the T33
  test shows this can't work, somebody else's message cancels the request and the chat says why.
- **R19** Nobody can attach something they can't use themselves, the owner included, in a private
  or shared chat or project: **403**. Only new or repointed items are checked, so a chat with older
  attachments still saves. A member may attach content the owner can't open; it reaches the AI only
  in runs by people who can. Replies in those runs can quote it to everyone in the chat, which is
  accepted.
- **R5** Tool approval prompts and frontend tools go only to the sender's SSE response. Watching
  tabs show tool calls read-only.
- **R6** One run per chat. Sending while a reply runs, or while the queue isn't empty, puts the
  message in the queue instead; the composer never blocks. The same goes for private chats. A lock whose run hasn't sent a
  heartbeat for 90 seconds counts as free.
- **R7** The queue runs oldest first. When a run ends, the oldest item's sender gets `yourTurn`
  and their tab sends it. If two tabs send at once, the run lock picks one; the other stays
  queued for the next turn. While a tool approval request waits for someone's answer, their queued
  messages in that chat get no turn and miss none: they keep their place, and others' messages go,
  from behind them too. The hold ends when the request does (approved or denied, once that reply
  has finished; cancelled; or the sender's access is lost). A reply that asks again keeps holding.
  A message typed and sent with the request on screen is not held: it cancels the request when its
  turn comes, after the sender's older queued messages, which it releases. It counts only for the
  requests it saw (by tool call id): it never cancels one asked later, and one whose id another
  request in the chat also has is held. A tab whose approval card is still up when its turn comes
  keeps the message and reads the chat again, taking down a card whose request is answered or gone;
  no turn is counted as missed. That sender gets no turn for 15 seconds while others' messages go;
  after 8 such turns they also go behind everyone else, until a run of their own. A chat too long
  to read in one go keeps the card. Another person's request holds nothing. This is the same in private
  chats. The server decides the hold.
- **R8** A queued message lives in its sender's tab. Only the sender can delete or edit it.
  Edit takes it out of the queue and puts its text back in the message box, above anything
  already typed there; sending it again puts it at the back of the queue. Once its turn has
  started, neither is offered. Closing the tab, leaving or being removed drops it. A held message
  can be edited or deleted like any other; sending it again counts as typed now, so it has seen the
  requests on screen then.
- **R9** A user message stores its sender. Messages from before this feature show as the owner's.
- **R10** Every tab ends a run with the saved messages: on `runFinished`, after a gap in `seq`,
  and after reconnecting, it refetches `…/messages` and replaces what it streamed. User messages
  match by `aguiMessageId`; how replies match is settled in T10 and T16. Opening a chat calls `Watch` first, then fetches.
- **R11** Leaving or being removed takes effect at once: the chat leaves the user's lists, open
  tabs get `accessRemoved`, and later calls return **404**. Their messages and attachments stay.
- **R12** The owner can't leave without handing over to an active Collaborative member; they
  then stay as a member or leave too. With no collaborators, the owner can only delete. Stop
  sharing is a separate owner action: it removes everyone and the owner stays. For a chat in a
  project, the new owner must be a Collaborator on the project.
- **R13** A chat started in a Collaborative project appears for its owner and collaborators as
  soon as it is created, just before its first message is saved (`projectChanged:
  conversationAdded`, with the chat's summary), with no reload. A project Viewer gets no
  `conversationAdded` and sees it the next time their list loads. Its owner is whoever started it.
  Project members can't leave one of its chats, only the project.
- **R14** Project instructions stay owner-only. Project contexts and resources follow R2.
- **R15** A first-time Collaborative share sends the invite email. Changing an active share's
  access doesn't.
- **R16** Live and Snapshot shares, and project Viewers, are read-only and get no hub events except
  `accessRemoved`. One exception: someone lowered from Collaborator to Viewer gets one `members`
  event, so their tab reads it again. A move that leaves a collaborator able only to read sends
  them one `project` event for the same reason.
- **R17** Deleting a chat or project sends `accessRemoved` to every member.
- **R18** Agent memory follows the role. A Collaborator reads and changes a shared chat's memory,
  and a Collaborative project's memory, the same as the owner. A Viewer with Live updates reads
  it and can't change it. A Snapshot Viewer, or anyone removed, sees none. Someone who only has
  access to one chat never sees its project's memory list. "About you" memory and personal
  context in a run are always the sender's. In a chat someone else can write in, a run loads no
  "about you" notes saved earlier (R24).

## Collaborative chat (member)

Opens from "Shared with me", or from a shared project in the sidebar.

![Collaborative chat, member view](./mockups/collaborative-chat.png)

[Mockup source](./mockups/collaborative-chat.html)

| When | The screen |
|---|---|
| Another member's reply runs | Their reply streams in; "Replying to Priya Shah…"; the composer still sends |
| You send while a reply runs | Your message shows greyed under the thread, "Queued", with edit and delete buttons |
| Your queued message's turn comes | It runs from your tab, like a normal send; the grey goes |
| Your queued message is held for your approval (R7) | Greyed, "Waiting for you to answer the request above", with edit and delete buttons; others see "Queued" |
| Others have queued messages | Shown greyed with their name, "Queued", no buttons |
| Someone types | "Sam Okafor is typing…" under the thread |
| You open the chat mid-reply | "Priya Shah's reply is running…" until it finishes, then the full reply |
| Hub disconnects | Retries with the backoffice's reconnect policy; on reconnect, refetch messages and queue |
| Removed while open | Toast "You no longer have access", back to the section root |
| Agent limit blocks the sender | Their own error, as today; other members see nothing |

- The sidebar row and the project row carry the "shared" entity sign. Its label for a member is
  "Shared by \<owner\>", for the owner "Shared".
- Other people's messages use Umbraco pink: `--uui-color-current` background with
  `--uui-color-current-contrast` text. Your own keep `--uui-color-selected`. Queued messages use
  the same colours at reduced opacity.
- A member's composer, contexts and resources work as for the owner, except the agent picker,
  which is read-only.

## Collaborative chat (owner)

![Collaborative chat, owner view](./mockups/owner-view.png)

[Mockup source](./mockups/owner-view.html)

- Row buttons in "Shared with" are entity actions for the `uai:share` entity type, shown as
  icon buttons on hover. This feature registers Make owner (crown; owner only, Collaborative
  rows only) and Remove (trash; owner only). The list itself has no button code, so other
  extensions can add row buttons too.
- "Stop sharing" sits under the list, for the owner only, with a confirm dialog.
- Make owner opens a confirm dialog: "Make Jo Lindqvist the owner? You'll stay as a
  collaborator."
- Each row shows the person's role: "Collaborator", "Viewer" or "Viewer (snapshot)" for
  Collaborative, Live and Snapshot shares.

## Share picker

Opens from "Choose" in the "Shared with" section, as today.

![Share picker with access choices](./mockups/share-picker-modal.png)

[Mockup source](./mockups/share-picker-modal.html)

- **Role:** "Collaborator" (Collaborative) or "Viewer". With "Viewer", a second field,
  **Updates**, offers "Live: includes new messages" (Live) or "Snapshot: messages so far"
  (Snapshot).
- The same picker serves projects, without Updates: a project Viewer is always Live.
- The API keeps `scopeMode` values; only the labels change.
- **v19 only:** knowledge sets come with the agent, which only the owner picks. A knowledge
  search during a member's run runs as that member (R3).

## Leave dialogs

![Member leave dialog](./mockups/leave-dialog.png)

[Mockup source](./mockups/leave-dialog.html)

![Owner leave dialog](./mockups/owner-leave-dialog.png)

[Mockup source](./mockups/owner-leave-dialog.html)

- Leave is also an entity action on the chat and project in the sidebar ("Leave…").
- The owner's Leave opens a dialog explaining they must hand over first. **Choose new owner…**
  opens core's user picker (`UMB_USER_PICKER_MODAL`, `multiple: false`) with a
  `pickableFilter` that allows only active Collaborative members.
- With no Collaborative members, the owner's Leave is replaced by Delete.
- On success: toast "You left …", the item leaves the sidebar, and the section root opens if it
  was open.

## Project sharing

The project editor's Details view becomes two columns, like core's user group editor (Users
box on the right): the Details box on the left, and a "Shared with" box in a 350px right
column. On narrow screens the box drops below Details.

![Project editor with Shared with](./mockups/project-sharing.png)

[Mockup source](./mockups/project-sharing.html)

- The "Shared with" box holds the description line, the share rows (name, with the role as
  the detail line), Choose, and Stop sharing at the bottom for the owner. Row buttons are the
  same `uai:share` entity actions as on a chat.
- Members see the box without Choose, Stop sharing or row buttons.
- Members open the same editor read-only, except Contexts and Resources (R2, R14). The Save
  button saves attachments only.
- The member's leave dialog for a project says: "Chats you started stay in the project. You'll get
  them back if you're added again."
- Adding people shows: "They'll see every chat in this project, including existing ones" (R22).
- A member's "…" menu on the project has Leave project. The owner's has Leave project, which
  opens the owner leave dialog.
- Shared projects show in the Projects group with the shared sign, not in "Shared with me".
- A new chat another member starts appears in the project's list at once (R13).

## Project chats

A Chats tab in the project editor, on Umbraco's standard collection, for everyone the project is
shared with and for the owner of an unshared project.

- Columns: name, started by, last activity, created. Sorted by last activity (R23); name and
  created can be sorted too.
- Search by name, and a filter: "Everyone's" or "Started by me". Pages like other collections.
- A row opens the chat. Row actions are the chat's own entity actions, by the caller's access.
- Empty: "No chats in this project yet", with New chat for those who can start one. No match: the
  collection's own "no results".
- The sidebar keeps projects expandable, unlike the CMS's list view nodes, because people move
  between chats often. There are no folders.

**Endpoint:** `GET /conversations` takes `projectId`, `filter`, `startedByMe`, `orderBy`
(`lastActivity`, `name`, `created`), `orderDirection`, `skip` and `take`. Every one is optional and
today's calls behave as before. Rows add `startedByUserKey` and `startedByName`. A project the
caller has no access to gives an empty page.

## Invite email

![Collaborative invite email](./mockups/collaborative-invite-email.png)

[Mockup source](./mockups/collaborative-invite-email.html)

- Sent once per new Collaborative share, as R15. The project version reads "invited you to
  collaborate on a Copilot project" and links to the project.

## Targets

- Typing, `runStarted`, `queueChanged` and `conversationAdded` reach other members' open tabs
  within 1 second, on a single server.
- Copying events to the hub never delays the sender's own SSE stream: sends are queued, and a
  slow or failed hub send is dropped and logged, not retried. R10 repairs anything dropped.
- The member check on `stream-agui` adds at most one query to today's request.
