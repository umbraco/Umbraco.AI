# Decision Log

## feature-explore

- **2026-12-07** — Several members can write into one conversation. This reverses the
  `share-conversations` non-goal "multi-writer / collaborative editing", which was out of scope
  for read-only sharing only, not ruled out for good.
- **2026-12-07** — Only the owner of a chat or project can add people. Members can't invite others.
- **2026-12-07** — Members see every attached context, resource and tool, but each run uses only
  the sender's permissions. Killed: runs using the owner's permissions on members' behalf.
- **2026-12-07** — Sharing a project shares every chat started in it automatically.
- **2026-12-07** — Check core's SignalR server events before adding our own channel (user's ask);
  the finding that `ServerEvent` has no payload is in BRIEF.md's Unknowns for `feature-design`.
- **2026-12-07** — Built on the existing share as a third "Collaborative" option beside Snapshot
  and Live. Killed: a separate collaboration feature with its own member list.
- **2026-12-07** — The brief now guesses any member can attach context and resources, each marked
  with who added it, after the user asked how that would work. Was: owner-only attachments.
- **2026-12-07** — Why now: always the planned next step after read-only sharing, and we want to
  show it at Codegarden 2027.
- **2026-12-07** — MCP client tools follow the same rule as every other tool: they run as the
  sender, never as the owner or another member.

## feature-design

- **2026-12-07** — Collaborative is `AIConversationShareScopeMode.Collaborative = 2` on the existing
  share table. Killed: a separate members table.
- **2026-12-07** — Access is resolved by a new `IAIConversationAccessService` (Owner, Collaborator,
  Viewer, None). Killed: widening the owner check in `GetConversationAsync` (share-conversations
  decision 1 still holds).
- **2026-12-07** — The sender keeps the existing SSE endpoint; our own `CopilotWorkspaceHub` only
  copies AG-UI events to other members. Killed: moving all chat to SignalR (runs need the sender's
  HTTP request, the sidebar Copilot shares the library, AG-UI is request plus SSE, and unshared
  chats shouldn't depend on SignalR). Killed: core's server-events hub alone (no payload).
- **2026-12-07** — Projects get their own share table with Live and Collaborative only. Killed:
  project Snapshot (no single cutoff across many chats). Narrows brief guess 2.
- **2026-12-07** — Who added a context is a JSON `ContextAttributions` column beside `ContextIds`.
  Killed: moving contexts to a child table (changes public models).
- **2026-12-07** — One run per chat via a lock on the conversation row. Killed: in-memory lock
  (single server only).
- **2026-12-07** — A null sender or contributor means the owner; on a transfer they're filled with
  the old owner's key first, so old messages don't move to the new owner.
- **2026-12-07** — Treated the brief's 11 guesses as agreed when the user said "Continue".
- **2026-12-07** — Other members' messages use Umbraco pink (`--uui-color-current`), at the user's request. Was: neutral `--uui-color-surface-emphasis`.

## Review round 1 (PR #854)

- **2026-12-07** — Ships on CMS 17, 18 and 19 together. Was: 17 and 18.
- **2026-12-07** — The owner who leaves either hands over or stops sharing, which removes
  everyone and keeps the chat or project theirs. Was: must hand over.
- **2026-12-07** — Sending while a reply runs queues the message, shown greyed like a pending
  message; its sender can delete it but not edit it. Killed: blocking send with a 409 toast.
- **2026-12-07** — A queued message runs from its sender's own tab when its turn comes
  (`yourTurn`), sent to `stream-agui` with the queue id as its AG-UI message id. Killed: the server
  running it on the sender's behalf (frontend tools and approvals live in their browser).
- **2026-12-07** — Who attached a context moves to child tables (`ConversationContext`,
  `ProjectContext`); `ContextIds` stays, obsolete, proxying to the new `Contexts`. Killed: the
  JSON `ContextAttributions` column (two lists to keep in step).
- **2026-12-07** — The share picker says "Can chat" or "Can view", and "Can view" asks whether it
  includes new messages. Stored values unchanged. Killed: showing Snapshot, Live and Collaborative
  side by side, where "Live" reads like the collaborative one.
- **2026-12-07** — No limit on shares. Was: 20.
- **2026-12-07** — Member rows use the standard entity-actions menu (Make owner, Change access,
  Remove); handing over uses core's user picker with a `pickableFilter`. Killed: a crown button
  and a custom "choose an owner" list.
- **2026-12-07** — The stream endpoint stays plain AG-UI: no new request fields; sender name in
  the user message's `name`; typing, queue and members are hub messages, not AG-UI events.
- **2026-12-07** — Tabs reconcile to the saved messages by message id on `runFinished`, a `seq`
  gap, or reconnect; `Watch` returns the active run and queue.
- **2026-12-07** — A new chat in a shared project appears for every member as soon as its first
  message is saved, with no reload.

## Review round 2 (PR #854)

- **2026-12-07** — `contextIds` keeps its shape everywhere (it matches agents, profiles and
  tests); the server attributes context changes to the caller, and responses add
  `contextAttributions`. Attribution is stored inside the existing `ContextIds` JSON. Killed:
  context child tables and an obsolete `ContextIds` proxy (round 1).
- **2026-12-07** — The queue lives in the senders' tabs, shared through the hub's in-memory copy;
  closing the tab drops your queued messages. Killed: the `QueuedMessage` table and queue
  endpoints (round 1).
- **2026-12-07** — The owner must hand over before leaving; stop sharing is a separate action
  that leaves the owner in place. Killed: stop sharing as a way to leave (round 1).
- **2026-12-07** — Row buttons in "Shared with" are entity actions shown as icon buttons; Make
  owner keeps its crown. The list has no owner-specific code. Killed: the "…" menu (round 1).
- **2026-12-07** — The stored column is renamed from `ContextIds` to `Contexts`, since it now
  holds ids with who added them. Internal only; the public `ContextIds` is unchanged. Killed: a
  second `ContextAttributions` column, and keeping the old column name.

## Review round 3 (PR #854)

- **2026-12-07** — Spec guesses agreed by the user.
- **2026-12-07** — A queued message can be edited: edit takes it out of the queue and puts its text
  back in the message box. Was: delete only.
- **2026-12-07** — The run lock uses a heartbeat (refreshed every 30 seconds, stale after 90).
  Killed: a fixed 10-minute timeout.
- **2026-12-07** — The `Contexts` column is widened to unlimited length; any limit is a service
  rule with its own message. Killed: keeping 4000 characters, which would break saves on chats
  with more than about 40 contexts.
- **2026-12-07** — The share picker asks for a **Role**, Collaborator or Viewer, and for Viewer
  an **Updates** choice, Live or Snapshot. Lists show Owner, Collaborator, Viewer, Viewer
  (snapshot). Killed: "Can chat" / "Can view" (round 1).
- **2026-12-07** — On v19, knowledge sets come with the agent (owner's choice); a knowledge search
  during a member's run runs as that member. Nothing to attribute per member.
- **2026-12-07** — A tab that opens a chat mid-reply shows "reply is running…" and then the full
  reply. Last architecture guess, agreed by the user. Killed: replaying buffered events.

## feature-plan

- **2026-12-07** — Storage and access come first (T1, T2): every later task, server and browser,
  needs members to read a chat, and today every read checks ownership.
- **2026-12-07** — The run lock (T7, T10) lands before the hub (T11–T14), so two members can
  never run at once even before live updates exist.
- **2026-12-07** — Tests are written per task alongside the code instead of a separate pending
  spec pass, matching the existing xUnit and vitest suites. (feature-plan, agent)
- **2026-12-07** — No demo site in the cloud session, so smoke checks are the integration tests
  and real builds; a click-through on a demo site is left for review. (feature-plan, agent)
- **2026-12-08** — The project editor shows "Shared with" as its own box in a right-hand
  column, the same layout as core's user group editor and its Users box. Killed: a "Shared
  with" property at the top of the Details box, which made the member list read like another
  attachment.

## MCP sign-ins

- **2026-12-22** — Shared MCP sign-ins work in collaborative chats, for any sender whose user group
  is allowed the server. Personal sign-ins are always the sender's own. Refines the 2026-12-07 rule
  that MCP tools run as the sender. Killed: blocking shared sign-ins in collaborative chats.
- **2026-12-22** — This feature is built before the MCP client, so MCP can rely on knowing who sent
  each message. MCP needs the server side only (T1 to T10).

## Before the build

- **2026-12-22** — Added R18 and tasks T23 and T24: agent memory shipped after this plan was
  written, and only lets owners change shared memory. Collaborators now can too, as the
  agent-memory plan said they would once collaborative chats shipped. A project's Live Viewers
  read its memory, matching a chat's. (feature-build, agent)
- **2026-12-22** — The build runs on the plan's own branch and PR #854, brought up to date with
  `v18/dev`, not a new branch. (feature-build, agent)
- **22-12-2026** Both migrations hand-edited from drop-and-add to RenameColumn (plus AlterColumn to nvarchar(max) on SQL Server) to keep context data (feature-build, task 1, agent)
- **22-12-2026** An update that carries no contributor keeps the stored one for contexts and resources; T3 must set kept items from the stored record, and cover an update that does carry one (feature-build, task 1, agent)
- **22-12-2026** Run lock fields are on the entity only, not on AIConversation as ARCHITECTURE's file tree says; T7 owns them (feature-build, task 1, agent)
- **22-12-2026** Until T8, the share endpoint already parses Collaborative; the recipient gets read access like Live and no write access (feature-build, task 1, agent)
- **22-12-2026** A project owner counts as Collaborator on a chat another user started in their project, in access checks and the chat list (feature-build, task 2, agent)
- **22-12-2026** A member's message read merges repeated turns in memory and writes nothing; only the owner's read saves the repair (feature-build, task 2, agent)
- **22-12-2026** Members get held memory text hidden by their own memory rights; the owner's read is unchanged (feature-build, task 2, agent)
- **22-12-2026** The ProjectId access check on create and move is left to T3 (feature-build, task 2, agent)
- **22-12-2026** A member changing someone else's resource (name, description, type, settings, injection mode) is forbidden; only its sort position is ignored instead, keeping the stored record (feature-build, task 3, agent)
- **22-12-2026** A member's new resource gets a server-side id, so a chosen id can't shadow a context's resource (feature-build, task 3, agent)
- **22-12-2026** What a non-owner adds or repoints is access-checked: a context must exist and all its resources be usable by them; content and media by read permission; unknown or internal types and unreadable settings are refused. Owners' additions are not checked (feature-build, task 3, agent)
- **22-12-2026** A project the caller can't use, or that doesn't exist, answers 400 Project not available on chat create and update (feature-build, task 3, agent)
- **22-12-2026** A member re-sending an item the owner removed meanwhile counts as adding it; duplicate context and resource ids are dropped, first wins; owners' new items are recorded with their key, only older rows stay blank (feature-build, task 3, agent)
- **22-12-2026** Attachment saves lock the chat or project row before reading it, on both providers, so the check and the write can't be overtaken (feature-build, task 3, agent)
- **22-12-2026** Project members count as active Collaborators, so ownership of a chat can be handed to them (feature-build, task 4, agent)
- **22-12-2026** An old owner who stays and already has access through the chat's project gets no share of their own, so their access ends with project membership; narrows the T4 task text, needs human sign-off (feature-build, task 4, agent)
- **22-12-2026** One members-changed notification covers remove, leave, stop sharing and hand over; it lists only users with no access left (feature-build, task 4, agent)
- **22-12-2026** Stop sharing with nothing to revoke succeeds and publishes nothing (feature-build, task 4, agent)
- **22-12-2026** Delete re-checks the owner inside the transaction, so an old owner cannot delete a chat handed over mid-request (feature-build, task 4, agent)
- **22-12-2026** A new owner may read held memory text: SPEC R18 gives a Collaborator the owner's memory rights and only a Collaborator can become owner, so no new redaction; pinned by NewOwnerReadTests (feature-build, task 4, agent)
- **22-12-2026** A project can't be deleted while it holds any chat, anyone's, archived too; checked inside the delete with the project row locked. A member's chat blocks the owner until that member moves or deletes it, even after the member was removed; needs human sign-off (feature-build, task 5, agent)
- **22-12-2026** *(Superseded by the R21 entry below, built in T26.)* Leaving or being removed from a project keeps the chats that person started: they still own them, and can still read what members wrote there, while remaining members can still read and write them. Every other chat in the project is lost at once, unless it is also shared with them directly. Needs human sign-off (feature-build, task 5, agent)
- **22-12-2026** Handing over a project moves only the project: chats keep their owners, senders and contributors; only the project's own contexts and resources with no contributor are recorded as the old owner's. Project memory goes with the project to the new owner; "About you" memory stays with its user (feature-build, task 5, agent)
- **22-12-2026** An old project owner who stays always gets a Collaborative share; there is no other way to stay (feature-build, task 5, agent)
- **22-12-2026** Creating a chat in a project, or moving one into it, re-checks membership inside the write and holds the project row, so a removed member can't slip a chat in and a delete can't miss one (feature-build, task 5, agent)
- **22-12-2026** A project save that found the project but no longer does at the write fails, rather than creating it again for the old owner (feature-build, task 5, agent)
- **22-12-2026** Nobody, the owner included, can attach something they can't use themselves (R19, T25). A member may attach content the owner can't open; it only reaches the AI in runs by people who can open it, and what those replies reveal to the others is accepted. Killed: also checking the person who attached it at run time (user)
- **22-12-2026** A project Viewer can read every chat in the project (R20). The spec offered the role but gave it no way to open a chat, which left it with nothing to view. Built into T8 and T9 (feature-build, agent)
- **22-12-2026** The T3 context rule now applies to owners too: a context is refused if any one of its resources is unreadable by the person attaching it, although a run would only leave that resource out; needs human sign-off (feature-build, task 25, agent)
- **22-12-2026** A content resource with a blank contentId is allowed, because the document picker leaves one once cleared (feature-build, task 25, agent)
- **22-12-2026** Chats stay in the project when their starter leaves or is removed; the starter loses them until added back, and the project's owner has the owner's controls meanwhile, but not hand over or move out (R21, T26). Replaces the task 5 decision that they keep their chats. Killed: moving the chats out, handing them to the project's owner, and a transfer step when leaving (user)
- **22-12-2026** Make owner stays instant, with no accept step: the new owner is already a collaborator (user)
- **22-12-2026** Sharing a project warns that existing chats become visible (R22) (user)
- **22-12-2026** Open, for later: whether a shared project can hold private chats. Not in this build; every chat in a shared project is visible to its members until decided (user)
- **22-12-2026** The sender's name is never set on ChatMessage.AuthorName, so it can't reach the model or provider; it is set only on the AG-UI snapshot, and client-sent names are cleared there (feature-build, task 6, agent)
- **22-12-2026** A resent message keeps a stored sender only when its id, text and attachments all match; any difference counts as the caller's message (feature-build, task 6, agent)
- **22-12-2026** An exact replay of someone else's earlier message is stored again under the original sender, because the repeated-turn repair needs the repeated row (feature-build, task 6, agent)
- **22-12-2026** Saving a user message with no sender throws rather than guessing; a resent old message with no sender counts as the chat owner's (feature-build, task 6, agent)
- **22-12-2026** The messages endpoint returns the AG-UI message id as its own field, beside the server id, and tabs match on it; corrects the architecture, which took them to be the same (feature-build, agent)
- **22-12-2026** A new ActiveRunLockId column tells runs apart, added by amending the unreleased Collaboration migrations; any database that already ran them needs the column added by hand (feature-build, task 7, agent)
- **22-12-2026** IAIConversationRunLock is in Core and its class in Persistence; ReleaseAsync takes no cancellation token; a lock is stale at exactly 90 seconds, and a late heartbeat succeeds if nobody took over (feature-build, task 7, agent)
- **22-12-2026** The lock uses the registered TimeProvider, else TimeProvider.System (feature-build, task 7, agent)
- **22-12-2026** While a chat's starter is away, the project's owner may delete it, so a removed member's chat no longer blocks the project delete; narrows the task 5 entry about deletes (feature-build, task 26, agent)
- **22-12-2026** A chat in a project can only be handed to someone who collaborates on the project; a share on the chat alone is no longer enough, since the project's owner would stand in at once; narrows T4 and needs human sign-off (feature-build, task 26, agent)
- **22-12-2026** The project's owner standing in can't share the chat with its starter, and a change of project by them answers 403 (feature-build, task 26, agent)
- **22-12-2026** The project's owner standing in reads held memory text by their own memory rights, like any member, and their read saves no repair (feature-build, task 26, agent)
- **22-12-2026** A starter who is now a project Viewer drops out of the chat list and member reads, like any other Viewer, until T8 adds the Viewer's list and shared view (feature-build, task 26, agent)
- **22-12-2026** Busy projects get "Load more" in the sidebar and a searchable Chats tab (T27, T28), copying how the CMS handles large trees and list views. Projects still expand, unlike a CMS list view node. Folders are left for later: they only help when kept tidy, and shared ones need rules on who can move and rename (user)
- **22-12-2026** A conversation response says what the caller can do in `access` (`Owner`, `Collaborator`, `Viewer`; `None` only in the answer to handing over and leaving) and `isStandingIn` (the project's owner in the starter's place: no hand over, no move) (feature-build, task 8, agent)
- **22-12-2026** Pinned and shared state are the owner's: responses say false to anyone else, and `projectId` is null for a caller with no access to the project (feature-build, task 8, agent)
- **22-12-2026** A chat can only be handed to a user who exists, is approved and isn't locked out; the same for projects (feature-build, task 8, agent)
- **22-12-2026** The attach check ignores content and media that no longer exist, so one deleted page doesn't block a whole context (feature-build, task 8, agent)
- **22-12-2026** A reader with more than one share gets the widest: the whole chat if any of them is not a Snapshot. A share that isn't Live or Collaborative and has no cutoff shows nothing, a Snapshot included (feature-build, task 8, agent)
- **22-12-2026** Active Collaborators can list a project's shares; Viewers, strangers and removed people get 404; only the owner adds or removes them (feature-build, task 9, agent)
- **22-12-2026** The project attachment route returns the same shape GET shows that caller, instructions included; project responses have no owner-only fields (feature-build, task 9, agent)
- **22-12-2026** After handing a project over and leaving, the response says access None and still carries the project, as for chats (feature-build, task 9, agent)
- **22-12-2026** A cancelled project attachment save answers 400; a project Viewer gets 404 on the attachment route (feature-build, task 9, agent)
- **22-12-2026** The shared-with-me list is ordered newest share first, then project id, with no search (feature-build, task 9, agent)
- **22-12-2026** The refused project delete no longer says the remaining chats are all other people's, since one can be your own, created mid-delete (feature-build, task 9, agent)
- **22-12-2026** Added CanFollowConversationAsync to the access service instead of a new access level, so Viewer keeps its meaning and Snapshot alone does not read memory (feature-build, task 23, agent)
- **22-12-2026** The project's owner can change the memory of a collaborator's chat in their project, as they count as a Collaborator there (feature-build, task 23, agent)
- **22-12-2026** A Collaborator can move a shared memory into their own about-you, as an owner can (feature-build, task 23, agent)
- **22-12-2026** The shipped agent-memory SPEC R11 and R12 were left as written; this feature's SPEC R18 replaces them (feature-build, task 23, agent)
- **22-12-2026** Everything a member's run loads, and what others see of it, moves out of T10 into T29, which lands first (R24). The chat owner's read no longer skips held-memory hiding; replaces the task 4 decision, which would let a new owner read the old owner's held "about you" text (feature-build, agent)
- **22-12-2026** A chat's owner name is startedByName, with no second ownerName field; its hasActiveShares counts chat shares only, and it is also filled on the project list and attachment responses (feature-build, task 27, agent)
- **22-12-2026** filter matches titles only, separately from search; over 255 characters matches nothing; SQLite uses GLOB so non-English letters ignore case, but name order there folds A to Z only (feature-build, task 27, agent)
- **22-12-2026** Without orderDirection, name sorts A to Z and the dates newest first (feature-build, task 27, agent)
- **22-12-2026** The old controller GetAll is kept as NonAction and Obsolete (removed in v21); the new IAIConversationService overload falls back to the old one for a default query (feature-build, task 27, agent)
- **22-12-2026** A projectId filter reads that project's chats directly after the same access check, instead of the joined id sets, for speed (feature-build, task 27, agent)
- **22-12-2026** Pins are per user (R25) (user)
- **22-12-2026** Archiving a shared chat asks "just me" or "everyone" (R26, T30, T31) (user). Only the owner is asked; everyone else archives for themselves, because one member shouldn't clear a chat from their colleagues' lists (feature-build, agent)
- **22-12-2026** Memory hiding never pairs a result with a call: a call's text shows only to the person whose run made it, a result is judged by its own content, and anything unknown is hidden, so others see blank remember arguments even for shared memories (feature-build, task T29, agent)
- **22-12-2026** Saved rows are stamped with the run's sender as they are written; unstamped rows count as the first sender's only until a second person writes, then as nobody's (feature-build, task T29, agent)
- **22-12-2026** A project Viewer counts as having access to the project for what a run loads (feature-build, task T29, agent)
- **22-12-2026** Run session state (frozen memory list, stored approvals) is kept per sender inside the existing column, with no schema change (feature-build, task T29, agent)
- **22-12-2026** Files open through a new IAIFileThreadAccessProvider extension point in Umbraco.AI.Agent; a Snapshot viewer opens only files inside the snapshot, the Workspace section is required, and StoreAsync now refuses thread ids it could not read back (feature-build, task T29, agent)
- **23-12-2026** A run takes from the request only new user messages and results for the sender's own frontend tool calls still waiting; approval answers go through resume (feature-build, task T10, agent)
- **23-12-2026** A request with nothing for the sender to reply to answers 400 and changes nothing; 400 rather than 409 because the client queues on 409 (feature-build, task T10, agent)
- **23-12-2026** Resuming an approval that is not an open request of the sender's answers 403 and it is never applied; the next normal run by anyone auto-denies it as today; needs human sign-off (feature-build, task T10, agent)
- **23-12-2026** The last user message is the last one a person sent: deleting after it also deletes later approval requests and answers, so a redone turn asks again (feature-build, task T10, agent)
- **23-12-2026** A run that loses its lock is stopped with RUN_ERROR; a failed heartbeat call is logged and ignored; the closing event is held until the run is saved and the lock released (feature-build, task T10, agent)
- **23-12-2026** Project instructions and resources count as the sender's own content only for the project's current owner (feature-build, task T10, agent)
- **23-12-2026** A tool result posted after another person's message is moved last in the model's input only; stored rows keep their order (feature-build, task T10, agent)
- **23-12-2026** A stored message with no sender counts as the chat owner's for the delete check (feature-build, task T10, agent)
- **23-12-2026** Streamed reply ids are not saved; T16 replaces the streamed tail on refetch (feature-build, task T10, agent)
- **23-12-2026** The stream controller's old public constructor is obsolete, to be removed in v21 (feature-build, task T10, agent)
- **23-12-2026** Added T32 to keep what a stopped or failed run produced, before T16 and release (feature-build, task T10, agent)
- **23-12-2026** Guardrail-blocked runs save nothing; with output guardrails a cut-short reply loses its text, thoughts and files; with input guardrails nothing is saved before the model has answered (feature-build, task T32, agent)
- **23-12-2026** A run that fails before reaching the model pipeline saves nothing, as it is not yet known which guardrails apply (feature-build, task T32, agent)
- **23-12-2026** An unfinished call, an approved one included, is stored as Aborted and never runs again (feature-build, task T32, agent)
- **23-12-2026** Resending only the stopped message after a partial reply answers 400; redo or a new message works (feature-build, task T32, agent)
- **23-12-2026** The cut-short save is capped at 15 seconds, after a lock heartbeat; past the cap it is dropped and logged and the lock is freed (feature-build, task T32, agent)
- **23-12-2026** The cut-short save keeps a saved approval answer readable for the next run; the normal save path keeps the older no-argument approval bug (feature-build, task T32, agent)
- **23-12-2026** Owner for archiving for everyone is whoever the access service calls Owner now: the starter, or the project's owner standing in while the starter is away (SPEC R26); a returning starter is owner again (feature-build, task T30, agent)
- **23-12-2026** New routes PUT|DELETE conversations/{id}/pin and /archive/me for any reader, and /archive for the owner; responses add isArchivedForEveryone, with isArchived meaning either kind and no separate archived-for-me field (feature-build, task T30, agent)
- **23-12-2026** The old owner-only PUT sets the caller's own pin and compares isArchived with what the caller sees: unchanged does nothing, on archives for everyone, off restores the chat and the caller's own archive (feature-build, task T30, agent)
- **23-12-2026** The chat's IsPinned column is removed (SQLite drops it in place, without rebuilding the table); Down puts back the owner's pin and archive and loses everyone else's (feature-build, task T30, agent)
- **23-12-2026** A person's pins and own archives are removed when the user is deleted or their AI data erased, like other per-user rows (feature-build, task T30, agent)
- **23-12-2026** Archiving for everyone sends the save notifications and bumps the version; personal pin and archive send none (feature-build, task T30, agent)
- **23-12-2026** Shared with me gains includeArchived, default false (feature-build, task T30, agent)
- **23-12-2026** Only the owner and Collaborators can Watch or send and receive typing; Live and Snapshot viewers, project Viewers included, are refused (SPEC R16) (feature-build, task 11, agent)
- **23-12-2026** Typing goes only to other users' connections watching the chat, at most once a second per user; one watched chat per connection and at most 30 connections per user, not in SPEC (feature-build, task 11, agent)
- **23-12-2026** A hub connection closes when its access token expires and all of a user's connections close on sign-out; no Origin check, as in the CMS hubs, to be confirmed by a person before T12 (feature-build, task 11, agent)
- **23-12-2026** A waiting approval stays open when somebody else posts (R27, T33), proven by a small test first; if that fails, it is cancelled and the chat says why (user). Replaces the T10 auto-deny for other people's messages
- **23-12-2026** The hub refuses an Origin that is neither the request's host nor Umbraco:CMS:Security:BackOfficeHost, on negotiate and connect; no Origin still needs the token (orchestrator)
- **23-12-2026** Watchers get only a listed set of AG-UI events; messages snapshots, reasoning, state, steps and unknown custom events are held back, and errors are generic (feature-build, task 12, agent)
- **23-12-2026** Access is checked when each message is sent, kept for one second and cleared on membership changes, instead of once per run (feature-build, task 12, agent)
- **23-12-2026** A watcher gets approval_waiting with the tool call id and the sender's key and name, with nothing that can answer it (orchestrator, R27)
- **23-12-2026** A stopped or disconnected run reports failed: true; a run paused for approval reports failed: false (feature-build, task 12, agent)
- **23-12-2026** The model's stand-in result names nobody: it says the call waits for the person who sent that earlier message, and that someone else asking for the same action gets their own request (feature-build, task T33, agent)
- **23-12-2026** Losing access, being downgraded, moving the chat, handing it over or being removed as a user closes that person's waiting requests for good, shown as AccessChanged; the close runs after the change commits, one chat at a time (chat hand-over closes inside its own change) (feature-build, task T33, agent)
- **23-12-2026** Accepted gap, needs confirming: if the process stops or every retry fails between the change and the close, the request can be approved again should that person be let back in; while they are out they cannot (feature-build, task T33, agent)
- **23-12-2026** Accepted gap, needs confirming: a request saved by a reply still running when its chat is handed over stays open if the old owner stays a collaborator (feature-build, task T33, agent)
- **23-12-2026** Handing over a project leaves the old owner's waiting request in a chat they started, if they stay in the project; a disabled user or one without the Workspace section also keeps theirs, though they cannot reach it (feature-build, task T33, agent)
- **23-12-2026** At most once: before an approval-required tool runs, a mark is saved on the request; the same tool with the same normalised arguments closes other open requests; a denial is marked too, so redo cannot reopen either (feature-build, task T33, agent)
- **23-12-2026** A resume with no new message denies only the unanswered requests of the same reply; a new message cancels all the sender's requests, even if a guardrail then blocks it (feature-build, task T33, agent)
- **23-12-2026** The messages read gives each message toolApprovals for everyone who can read the chat except Snapshot viewers (feature-build, task T33, agent)
- **23-12-2026** A queued item stays 60 seconds after its connection closes; queuing the same id again keeps its place and server time. After a server restart the order is the order of re-arrival (feature-build, task 13, agent)
- **23-12-2026** yourTurn goes to the tab that queued the item, only after the run lock is free, and at once if nothing is running; it has 15 seconds, then the next item is offered, and an item is removed after 3 missed turns. Any run starting cancels the turn, approval resumes included, and the loser stays queued (feature-build, task 13, agent)
- **23-12-2026** A send refused with 409 for the turn holder is not a miss, up to 8 times between runs, so a lock left by a crash or failed release doesn't lose the message (feature-build, task 13, agent)
- **23-12-2026** A queued item leaves when its sender's run takes the lock with its id, even if that request is then refused (feature-build, task 13, agent)
- **23-12-2026** Queue limits: 16,000 characters, 10 per person per chat, 50 per chat, 50 per person across chats; this hub accepts messages up to 128 KB; no rate limit on Queue (feature-build, task 13, agent)
- **23-12-2026** Lowering a member from Collaborator to Viewer publishes members-changed and sends that person one members change, an exception to R16 that a person should confirm (feature-build, task 14, agent)
- **23-12-2026** Project Viewers get no conversationAdded and no change events, as R16 says, although R13 says every project member (feature-build, task 14, agent)
- **23-12-2026** A delete sends members both the deleted change and accessRemoved; Viewers get accessRemoved only (feature-build, task 14, agent)
- **23-12-2026** Moving a chat into or out of a shared project sends no hub event in this task (feature-build, task 14, agent)
- **23-12-2026** T34 added: chat moves, archive for everyone, project renames and project attachments also reach open tabs (feature-build, orchestrator, agent)
- **23-12-2026** A move or an archive for everyone tells Viewers nothing new: no conversationAdded and no archive event (feature-build, task T34, agent)
- **23-12-2026** New change values: conversationChanged archive and project; projectChanged reuses title and attachments; a project description or instructions change sends nothing (feature-build, task T34, agent)
- **23-12-2026** A collaborator who keeps a moved chat gets conversationChanged project, including someone with only a direct share; no project id or name is sent. Replaces T14's note that a move sends no event (feature-build, task T34, agent)
- **23-12-2026** If who could open a chat before a move can't be read, nobody gets accessRemoved; queued messages are still dropped and the save goes ahead (feature-build, task T34, agent)
- **23-12-2026** An archived chat that moves is added to nobody's list (feature-build, task T34, agent)
- **23-12-2026** Sidebar pin, rename, move and archive now read the chat by id before writing, because the list row has no resources and writing it back removed them (feature-build, task 15, agent)
- **23-12-2026** Shared with me sends includeArchived: true now, ahead of T31, to keep today's list (feature-build, task 15, agent)
- **23-12-2026** In the dark theme other people's messages keep --uui-color-current as specified, though it matches your own bubble there; needs sign-off (feature-build, task T16, agent)
- **23-12-2026** UaiChatMessage is now Agent.UI's own type, extending the Agent type with optional sender and toolApprovals; Umbraco.AI.Agent is unchanged (feature-build, task T16, agent)
- **23-12-2026** A restored waiting approval renders the live card with optional title, message and confirm phrase; T17 must not enable answering until the server returns them (feature-build, task T16, agent)
- **23-12-2026** Waiting approvals in one reply are answered together, and their buttons are hidden while any reply runs (feature-build, task T16, agent)
- **23-12-2026** Reloading messages drops local-only notices such as error text and a guardrail-blocked turn; needs sign-off (feature-build, task T16, agent)
- **23-12-2026** Edit and delete on a queued message are labelled 'Edit queued message' and 'Delete queued message' rather than the general words (feature-build, task T16, agent)
- **23-12-2026** T35 added before T17: a waiting approval opened again later needs its title, message and confirm phrase from the server (feature-build, orchestrator, agent)
- **29-12-2026** At most 16 reopened-approval lookups run at once across the whole process; a slot is freed only when the lookup ends. If 16 hang for good, reopened approvals get no title or phrase until a restart (live approvals are unaffected). Consider one running lookup per user and call with T17's refetching (feature-build, task T35, agent)
- **29-12-2026** The sender's message is relayed live to members with the run's first output, so a guardrail-blocked message is never shown; nothing about saving changed (feature-build, task T17, agent)
- **29-12-2026** Reconnect is the client's own loop and asks for a token only while it is valid or the user was recently active, so an idle member stops getting live updates until they come back (feature-build, task T17, agent)
- **29-12-2026** Regenerate reads the stored chat first and gives way if someone has written since (feature-build, task T17, agent)
- **29-12-2026** A shared chat is read again after your own successful run; failed messages and notices are kept across reloads until a later turn completes (feature-build, task T17, agent)
- **29-12-2026** A queued message for a chat that is not open is sent in the background with no frontend tools (feature-build, task T17, agent)
- **29-12-2026** The agent picker is read-only for members, through a new optional flag in Agent.UI (feature-build, task T17, agent)
- **29-12-2026** The share picker still defaults a new person to Viewer and Snapshot, though the mockup shows Live; needs human sign-off (feature-build, task 18, agent)
- **29-12-2026** A role is changed by picking the same person again, with their current Role and Updates preselected (feature-build, task 18, agent)
- **29-12-2026** Remove has no confirm, as before (feature-build, task 18, agent)
- **29-12-2026** The owner row shows to everyone except the starter; a project owner standing in gets Choose, Remove and Stop sharing but no Make owner (feature-build, task 18, agent)
- **29-12-2026** Make owner still shows for someone shared only on a chat in a project; the server refusal is shown as a plain message naming the project rule (feature-build, task 18, agent)
- **29-12-2026** No Leave on any chat in a project, its owner included: they leave the project, and can hand a chat over with Make owner (feature-build, task 19, agent)
- **29-12-2026** The owner leave dialog is a routed modal registered in the chat, draft, project and launcher views, because the core user picker closes itself without a route (feature-build, task 19, agent)
- **29-12-2026** Menus only offer what the server allows: pin, rename, archive and delete are owner only, Move is hidden from a stand-in, project New chat needs write access and Delete needs ownership (feature-build, task 19, agent)
- **29-12-2026** Stay as a collaborator is unticked by default; the panel's Leave button also shows for Viewers; the removed notice is suppressed only in the tab the person left from (feature-build, task 19, agent)
- **29-12-2026** Shared with me rows read access on first hover, focus or click, not on load, and at most every 5 seconds after (feature-build, task 19, agent)
- **29-12-2026** Chat and project attachment edits use PUT …/attachments for owners too, so they don't write back the rest of a stale copy (feature-build, task 20, agent)
- **29-12-2026** A 403 rolls back every attachment edit in that save and reloads the server's lists; a refused new chat or project keeps its attachments and asks the user to remove one, since the refusal doesn't name it. Other failures keep the edits in the project editor and roll back in a chat, which has no Save button; needs human sign-off (feature-build, task 20, agent)
- **29-12-2026** "Added by" replaces the alias or description line on every attachment, in private chats too, and inherited project rows show it instead of the mockup's "Project resource"; needs human sign-off (feature-build, task 20, agent)
- **29-12-2026** A project save re-reads the project and merges your attachment changes onto it (feature-build, task 20, agent)
- **29-12-2026** Project editor resources are compact rows for everyone, as in the mockup, replacing the card grid (feature-build, task 20, agent)
- **29-12-2026** The tab keeps the hub connected while the Copilot Workspace sidebar is on screen, not elsewhere in the backoffice; the idle-token guard is unchanged (S7.3, ARCHITECTURE) (feature-build, task 21, agent)
- **29-12-2026** The sidebar refetches all its lists on every hub reconnect, including after each token expiry (feature-build, task 21, agent)
- **29-12-2026** On a live change the owner's unsaved name, description and instructions win over the server's; they are dropped if the user is no longer the owner (feature-build, task 21, agent)
- **29-12-2026** A Viewer's Shared with box shows only the owner, because a Viewer can't list shares; members also see the Owner row (feature-build, task 21, agent)
- **29-12-2026** A member's chat rows inside a shared project carry no shared sign; only the project row does (feature-build, task 21, agent)
- **29-12-2026** Your own queued message waits while a request to you is open, and goes out after you answer; other people's go ahead of it (added as T36, user)
- **29-12-2026** A chat shared directly with you and also in a project shared with you shows in both places; needs human sign-off (feature-build, task 28, agent)
- **29-12-2026** While the pointer or focus is in a list its rows stay put and new chats go after them, with 50 spare rows read; Shared with me is not held (feature-build, task 28, agent)
- **29-12-2026** The Chats tab is the project editor's second tab, uses the CMS collection Load more button in the sidebar, and can't be sorted by Started by (feature-build, task 28, agent)
- **29-12-2026** Sidebar order falls back to the created date when a chat has no activity (feature-build, task 28, agent)
- **29-12-2026** A project chat's share box says: Not shared on its own. Everyone in this project can see it. (feature-build, task 28, agent)
- **29-12-2026** The server decides the hold and remembers per queued chat who has an open request, reading the saved chat only when it could have changed; it re-checks every 30 s while something is held (feature-build, task 36, agent)
- **29-12-2026** A queued message carries the tool call ids of the requests on screen when it was typed; it is released only when those cover every request still open, and then your earlier held messages go first, in order (feature-build, task 36, agent)
- **29-12-2026** A tool call id used by more than one stored request never releases a message; needs confirming, as it narrows the rule that a message typed after the request cancels it (feature-build, task 36, agent)
- **29-12-2026** Only the sender sees 'Waiting for you to answer the request above'; others see 'Queued'. Private and shared chats behave the same (feature-build, task 36, agent)
- **29-12-2026** A turn that arrives while a card is still on screen is handed back with a new hub method, Defer: no missed turn, only that sender waits 15 s, and after 8 times they go behind others (feature-build, task 36, agent)
- **29-12-2026** A live approval card is taken down when the whole saved chat no longer has its request or shows it answered; on a partial read it stays (feature-build, task 36, agent)
- **29-12-2026** The owner of a chat nobody else can see archives it with no question (as for everyone), and Archived shows no mark on it; if the project can't be read, the owner is asked (feature-build, task T31, agent)
- **29-12-2026** Chats archived for everyone carry an icon with the tooltip "Archived for everyone"; a member whose own archive also applies gets no Restore until the owner restores; the owner's Restore also ends their own archive (feature-build, task T31, agent)
- **29-12-2026** Leave is offered only where there is a direct share to leave, found by paging the lists; with project read access the wording says they can still read it (feature-build, task T31, agent)
- **29-12-2026** The open chat reads the server's pin and archive before saving, and sends nothing if that read fails (feature-build, task T31, agent)
- **29-12-2026** A Collaborator keeps memory actions on an archived chat, as the server still allows it and the owner keeps them (feature-build, task T24, agent)
- **29-12-2026** The project share picker warns about memory, worded for Viewer and for Collaborator (feature-build, task T24, agent)
- **29-12-2026** A chat memory note offers Move, Undo, Keep and Discard by the memory's own edit right; before that is known, a read-only chat offers nothing (feature-build, task T24, agent)
- **29-12-2026** The open project Memory tab is read again on a role change only, not on every project change (feature-build, task T24, agent)
- **29-12-2026** Project Viewers get an email too (S8.2), worded as read-only; only Collaborators are told they are invited to collaborate (feature-build, task 22, agent)
- **29-12-2026** Someone removed and added again gets a new email, as it is a new share; changing a role or handing over sends none (feature-build, task 22, agent)
- **29-12-2026** Share emails keep the existing handler's behaviour for skipped recipients, failed sends, language (English) and settings (none) (feature-build, task 22, agent)
- **29-12-2026** `PUT conversations/{id}` without `isArchived` now leaves the archive alone; before, and on `v18/dev`, it restored an archived chat. A sent value behaves as before, and released clients always send it. Leaving out `isPinned` still unpins (final review, fix round 1, agent)
- **29-12-2026** `isArchived` stays a `bool` on the released request type, which records whether it was sent; the OpenAPI schema marks it optional (final review, fix round 1, agent)
- **29-12-2026** The run coordinator and relay are internal, resolved by the released controller constructor, so the coordinator is registered as a singleton (final review, fix round 1, agent)
- **29-12-2026** For the model only, a late approval's turn is moved after other people's later turns; the stored order is unchanged (final review, fix round 1, agent)
- **02-01-2027** Everything in a shared chat is open to everyone in it; only resources and tools are limited per user. What one person's run pulls into the chat is the responsibility of whoever let the others in (final review, fix round 2, user)
- **02-01-2027** Limits on private memories apply only where others can write, not in chats shared for viewing only. The AI keeps seeing its own earlier saves in the chat (final review, fix round 2, user)
- **02-01-2027** "You and this agent" notes need no check of their own, as a chat others can write in claims its project's or its own memory first. A test pins it (final review, fix round 2, agent)
- **02-01-2027** If who can write can't be told in a private chat, "about you" is left out and "you and this agent" still loads (final review, fix round 2, agent)
- **02-01-2027** Anyone running who isn't the owner counts as others writing; a project owner standing in counts as the owner (final review, fix round 2, agent)
- **02-01-2027** The one prompt line also says 'forget' and 'replaces' can't reach earlier notes, and points to "Your AI memory" (final review, fix round 2, agent)
- **02-01-2027** The "full" pointer replaces "merge or forget" only for "about you" while its notes are hidden; the reason code stays "full" (final review, fix round 2, agent)
- **02-01-2027** Three memory screen texts say "except in chats where others can write"; share picker texts are unchanged (final review, fix round 2, agent)
