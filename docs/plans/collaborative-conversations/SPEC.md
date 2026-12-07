# Spec: Collaborative conversations

> [!IMPORTANT]
> **7 guesses need your OK.**
>
> 1. Other people's messages stay on the right like your own, with their name above.\
>    *If not:* other people's messages go on the left, beside the AI's replies.
> 2. Only the owner renames the chat, picks its agent, and pins or archives it. Members can't
>    change the agent.\
>    *If not:* any member can switch the agent, and the next run uses it.
> 3. Regenerate (`DELETE …/messages/after-last-user`) is allowed for the person who sent the
>    last user message, and for the owner.\
>    *If not:* owner only.
> 4. A chat or project has at most 20 active shares (all modes together).\
>    *If not:* no limit, or a different number.
> 5. A browser sends `Typing` at most every 3 seconds while someone types. Others hide "is
>    typing" 6 seconds after the last one.\
>    *If not:* other timings.
> 6. Making someone owner is a crown action on their row, owner only. An owner who leaves must
>    pick a new owner in the same dialog.\
>    *If not:* "Make owner" lives in the entity-action menu instead.
> 7. A tab only gets reply text for the chat it has open (`Watch`). Every other change (new
>    chat in a shared project, someone removed) reaches all of that user's tabs.\
>    *If not:* every tab gets every event for every chat the user is in.

## Endpoints

Base path: `/umbraco/ai/management/api/v1`. Every route keeps today's section policy (Copilot
Workspace access). "Member" means an active Collaborative share on the chat, or on its project.

**Changed: `POST /conversations/{id}/shares`** `{ userKeys, scopeMode }`, `scopeMode` now also
`"Collaborative"`
- **200** `ConversationShareResponseModel[]`
- **400** more than 20 active shares, or a user key that isn't a backoffice user
- **404** not the owner

**Changed: `GET /conversations/{id}/shared-view`** adds `access` (`"Collaborator"` or
`"Viewer"`) and, per message, `senderUserKey` and `senderName`. A Collaborative share has no
cutoff.

**Changed: `GET /conversations/{id}/messages`** now also for members. Each message adds
`senderUserKey` and `senderName` (null on assistant and tool messages).

**Changed: `POST /conversations/{id}/stream-agui`** now also for members
- **200** `text/event-stream`, as today, run as the caller
- **403** the caller can't use the chat's agent (agent user group limit)
- **404** not the owner or a member
- **409** `{ activeRunUserKey, activeRunUserName }` another reply is running

**Changed: `DELETE /conversations/{id}/messages/after-last-user`** for the owner, or the member
who sent the last user message. **403** for anyone else.

**New: `PUT /conversations/{id}/attachments`** `{ contextIds, resources }`, the full list
- **200** `ConversationResponseModel`
- **403** the change removes an item someone else added, and the caller isn't the owner
- **404** not the owner or a member

**New: `DELETE /conversations/{id}/shares/me`** leave
- **204** left
- **400** the caller is the owner (they transfer first)
- **404** no active share

**New: `PUT /conversations/{id}/owner`** `{ userKey, leave }`
- **200** `ConversationResponseModel`
- **400** `userKey` isn't an active Collaborative member
- **404** not the owner

**New: project sharing**, same shapes as the conversation routes above, under
`/projects/{id}`: `POST shares`, `GET shares`, `DELETE shares/{userKey}`, `DELETE shares/me`,
`PUT owner`, `PUT attachments`. `scopeMode` is `"Live"` or `"Collaborative"`; `"Snapshot"` is
**400**.

**New: `GET /projects/shared-with-me`** `?skip&take`
- **200** `PagedViewModel<SharedProjectResponseModel>` (`id`, `name`, `ownerName`, `scopeMode`)

**Changed: `GET /conversations`** also returns chats in projects shared with the caller as
Collaborative, with `access: "Collaborator"`.

### Hub

Path `/umbraco/ai/copilot-workspace-hub`, SignalR, backoffice bearer token, same section policy.

```csharp
// browser -> server
Task Watch(Guid conversationId);    // member check; this connection gets reply text
Task Unwatch(Guid conversationId);
Task Typing(Guid conversationId);   // member check; fans out to other members

// server -> browser
typing({ conversationId, userKey, userName })
runStarted({ conversationId, runId, senderUserKey, senderName })
aguiEvent({ conversationId, runId, event })      // only to connections watching the chat
runFinished({ conversationId, runId, failed })
conversationChanged({ conversationId, change })  // "attachments" | "members" | "title" | "deleted"
projectChanged({ projectId, change })            // "conversationAdded" | "members" | "deleted"
accessRemoved({ conversationId?, projectId? })   // you were removed, or it was deleted
```

## Rules

- **R1** Only the owner adds, removes or changes the mode of a share, on a chat or a project.
- **R2** A Collaborative member can send messages, add contexts and resources, and remove only
  the ones they added. The owner can remove any.
- **R3** Every run uses the sender's identity: their agent limits, tool permissions, content and
  media read rights, and their MCP connections. Nothing runs as the owner on a member's behalf.
- **R4** Content and media resources a sender can't browse are left out of their run, silently,
  as today.
- **R5** Tool approval prompts and frontend tools go only to the sender's SSE response. Watching
  tabs show tool calls read-only.
- **R6** One run per chat. A second send gets **409** until the first finishes, fails, or its
  lock is 10 minutes old.
- **R7** A user message stores its sender. Messages from before this feature show as the owner's.
- **R8** Leaving or being removed takes effect at once: the chat leaves the user's lists, open
  tabs get `accessRemoved`, and later calls return **404**. Their messages and attachments stay.
- **R9** The owner can't leave without naming a new owner, who must be an active Collaborative
  member. The old owner becomes a Collaborative member, or leaves if `leave` is true.
- **R10** A chat started in a Collaborative project is visible to every project member at once
  (`projectChanged: conversationAdded`). Its owner is whoever started it. Project members can't
  leave one of its chats, only the project.
- **R11** Project instructions stay owner-only. Project contexts and resources follow R2.
- **R12** A first-time Collaborative share sends the invite email. Changing an active share's
  mode doesn't.
- **R13** Live and Snapshot shares behave as today: read-only, no hub events except
  `accessRemoved`.
- **R14** Deleting a chat or project sends `accessRemoved` to every member.

## Collaborative chat (member)

Opens from "Shared with me", or from a shared project in the sidebar.

![Collaborative chat, member view](./mockups/collaborative-chat.png)

[Mockup source](./mockups/collaborative-chat.html)

| When | The screen |
|---|---|
| Another member's reply runs | Their reply streams in; send disabled; "Replying to Priya Shah…" |
| Someone types | "Sam Okafor is typing…" under the thread |
| Send gets 409 | Draft kept; toast: "Wait for Sam's reply to finish" |
| Hub disconnects | Retries with the backoffice's reconnect policy; on reconnect, refetch messages |
| Removed while open | Toast "You no longer have access", back to the section root |
| Agent limit blocks the sender | Their own error, as today; other members see nothing |

- The sidebar row and the project row carry the "shared" entity sign. Its label for a member is
  "Shared by \<owner\>", for the owner "Shared".
- Other people's messages use Umbraco pink: `--uui-color-current` background with
  `--uui-color-current-contrast` text. Your own keep `--uui-color-selected`.
- A member's composer, contexts and resources work as for the owner, except the agent picker,
  which is read-only.

## Collaborative chat (owner)

![Collaborative chat, owner view](./mockups/owner-view.png)

[Mockup source](./mockups/owner-view.html)

- Hovering a Collaborative member shows Make owner (crown) and Remove. Live and Snapshot rows show
  Remove only, as today.
- Make owner opens a confirm dialog: "Make Jo Lindqvist the owner? You'll stay as a
  collaborator."
- "Leave conversation" for the owner opens the "Choose a new owner" dialog below. With no
  Collaborative members, the button reads "Delete conversation" and runs today's delete.

## Share picker

Opens from "Choose" in the "Shared with" section, as today.

![Share picker with Collaborative selected](./mockups/share-picker-modal.png)

[Mockup source](./mockups/share-picker-modal.html)

- The description under Mode changes with the selection: Snapshot and Live keep today's text.
- The same picker serves projects, without the Snapshot option.

## Leave dialogs

![Member leave dialog](./mockups/leave-dialog.png)

[Mockup source](./mockups/leave-dialog.html)

![Owner leave dialog](./mockups/owner-leave-dialog.png)

[Mockup source](./mockups/owner-leave-dialog.html)

- Leave is also an entity action on the chat and project in the sidebar ("Leave…").
- The owner dialog lists only active Collaborative members, the first one selected.
- On success: toast "You left …", the item leaves the sidebar, and the section root opens if it
  was open.

## Project sharing

The project editor's Details box gains "Shared with" as its first property.

![Project editor with Shared with](./mockups/project-sharing.png)

[Mockup source](./mockups/project-sharing.html)

- Members open the same editor read-only, except Contexts and Resources (R2, R11). The Save
  button saves attachments only.
- A member's "…" menu on the project has Leave project. The owner's has Leave project, which
  opens the owner leave dialog.
- Shared projects show in the Projects group with the shared sign, not in "Shared with me".

## Invite email

![Collaborative invite email](./mockups/collaborative-invite-email.png)

[Mockup source](./mockups/collaborative-invite-email.html)

- Sent once per new Collaborative share, as R12. The project version reads "invited you to
  collaborate on a Copilot project" and links to the project.

## Targets

- Typing and `runStarted` reach other members' open tabs within 1 second, on a single server.
- Copying events to the hub never delays the sender's own SSE stream: sends are queued, and a
  slow or failed hub send is dropped and logged, not retried.
- The member check on `stream-agui` adds at most one query to today's request.
