# Stories: Collaborative conversations

Each story's criteria are numbered so `PLAN.md` can point at them (S2.3 is story S2, criterion 3).
"Owner", "Collaborator" and "Viewer" are the roles in SPEC; "member" means a Collaborator.

## S1. Share a chat as a collaborator

As a chat owner, I want to share a chat with colleagues so they can chat in it with me.

1. **Given** I own a chat, **when** I share it with Jo as Collaborator, **then** Jo gets an active
   Collaborative share and the invite email.
2. **Given** I share with Jo as Viewer, **when** I choose Live or Snapshot under Updates, **then**
   Jo gets a Live or Snapshot share, as today.
3. **Given** Jo already has an active share, **when** I change Jo's role, **then** the share is
   updated in place and no second email is sent.
4. **Given** I'm not the owner, **when** I try to add, remove or change a share, **then** I get
   404.
5. **Given** the "Shared with" list, **when** it shows each person, **then** it shows Owner,
   Collaborator, Viewer or Viewer (snapshot).

## S2. Chat as a member, under my own permissions

As a collaborator, I want to send messages into a shared chat, and every run to use only my
permissions.

1. **Given** I'm a Collaborator, **when** I send a message, **then** the run streams back to me
   over SSE as it does for the owner.
2. **Given** a member's run, **when** tools, content and media lookups, agent limits or MCP calls
   run, **then** they use the sender's identity, not the owner's.
3. **Given** a member's run, **when** the user message is saved, **then** it stores the sender's
   user key, and messages from before this feature count as the owner's.
4. **Given** a chat's messages, **when** anyone reads them, **then** each user message carries
   `senderUserKey` and `senderName`, and the AG-UI `MESSAGES_SNAPSHOT` carries the name in
   `name`.
5. **Given** a message from someone else, **when** it's shown, **then** it shows their name and
   uses the Umbraco pink background with contrast text.
6. **Given** I'm a Viewer, or have no share, **when** I call `stream-agui`, **then** I get 404.
7. **Given** I'm a member, **when** I try to rename, change the agent, pin or archive, **then** I
   can't; the agent picker is read-only.

## S3. See the chat live

As a member, I want to see every message, reply and who's typing as it happens.

1. **Given** two members have the chat open, **when** one sends, **then** the other sees
   `runStarted` and the reply stream in, within a second on one server.
2. **Given** someone is typing, **when** they type, **then** other members see "<name> is
   typing…", hidden 6 seconds after the last keystroke signal.
3. **Given** a watching tab, **when** a run ends, a `seq` is missed, or the tab reconnects,
   **then** it refetches messages and replaces what it streamed, matched by message id.
4. **Given** I open a chat mid-reply, **when** it loads, **then** I see "<name>'s reply is
   running…" and the full reply once it finishes.
5. **Given** a watching tab, **when** copied events include tool calls or approvals, **then** it
   shows them read-only and never runs a tool or answers an approval.
6. **Given** a hub send to a watcher is slow or fails, **then** the sender's own stream is not
   delayed.

## S4. Queue a message while another reply runs

As a member, I want to send while someone else's reply runs, and have my message wait its turn.

1. **Given** a reply is running, **when** I send, **then** my message shows greyed as "Queued" and
   every member sees it in the queue.
2. **Given** a queue, **when** the running reply ends, **then** the oldest queued message's sender
   gets their turn and their tab sends it as a normal run.
3. **Given** two tabs send at once, **then** the run lock lets one run and the other stays queued.
4. **Given** my queued message, **when** I delete it, **then** it leaves the queue for everyone.
5. **Given** my queued message, **when** I edit it, **then** it leaves the queue and its text goes
   back in the message box above anything already typed.
6. **Given** I close the tab, leave or am removed, **then** my queued messages are dropped.
7. **Given** a server dies mid-run, **when** the lock hasn't had a heartbeat for 90 seconds,
   **then** the next send can take it.

## S5. Add context and resources as a member

As a member, I want to attach context and resources, and see who added each one.

1. **Given** I'm a member, **when** I add a context or resource, **then** it's attached and
   recorded as added by me.
2. **Given** an attachment someone else added, **when** I try to remove it as a member, **then**
   I get 403; the owner can remove anything.
3. **Given** a chat or project, **when** it's read, **then** the response carries
   `contextAttributions` and each resource's `addedByUserKey` and `addedByName`; `contextIds` is
   unchanged.
4. **Given** a chat saved before this feature with many contexts, **when** it's saved again,
   **then** it saves without error (the column is unlimited).
5. **Given** a project, **when** a member edits it, **then** only contexts and resources change;
   instructions stay owner-only.

## S6. Leave, remove, stop sharing, hand over

As a member or owner, I want to leave or end sharing cleanly.

1. **Given** I'm a member, **when** I leave, **then** my share is revoked at once, the chat leaves
   my lists, my open tabs get `accessRemoved`, and my messages stay.
2. **Given** I'm the owner, **when** I remove a member, **then** the same happens for them.
3. **Given** I'm the owner, **when** I stop sharing, **then** every share is revoked, every member
   gets `accessRemoved`, and the chat stays mine.
4. **Given** I'm the owner with collaborators, **when** I choose a new owner, **then** they become
   owner, I become a Collaborator or leave, and older messages with no sender stay attributed to
   me.
5. **Given** I'm the owner with no collaborators, **then** I can't leave, only delete.
6. **Given** a member row, **when** its buttons render, **then** they come from entity actions
   (Make owner with a crown, Remove), not from code in the list.

## S7. Share a project

As a project owner, I want collaborators to work in every chat in the project.

1. **Given** I own a project, **when** I share it as Collaborator or Viewer (Live only), **then**
   it's shared; Snapshot is 400.
2. **Given** I'm a project Collaborator, **when** I list chats, **then** I see every chat in the
   project, with Collaborator access.
3. **Given** a project member starts a chat, **when** its first message is saved, **then** every
   project member's sidebar shows it at once, without a reload.
4. **Given** I'm a project member, **when** I leave, **then** I leave the whole project, not one
   chat.
5. **Given** the project editor, **when** a member opens it, **then** it's read-only except
   contexts and resources.

## S8. Invite email

1. **Given** a first-time Collaborative share on a chat, **then** the email says "invited you to
   collaborate" and links to the chat.
2. **Given** a first-time share on a project, **then** the email names the project and links to
   it.

## S9. Find a chat in a busy project

As someone in a shared project, I want to find a chat without scrolling past everyone else's.

1. **Given** a project with more than 10 chats, **when** I expand it in the sidebar, **then** I see
   the 10 most recently active and "Load more".
2. **Given** the project's Chats tab, **when** I search by name or choose "Started by me", **then**
   only matching chats show, across every page.
3. **Given** a colleague posts while I'm pointing at the list, **when** their chat moves up,
   **then** nothing shifts until I leave the list.
4. **Given** the Chats tab, **when** I look at a row, **then** I see who started the chat and when
   it was last active.

## S10. Tidy my own list

As someone in a shared chat, I want to pin and archive without changing anyone else's list.

1. **Given** a chat shared with me, **when** I pin it, **then** it's pinned for me only.
2. **Given** I own a shared chat, **when** I archive it, **then** I'm asked whether it's for just me
   or for everyone, with "Just me" preselected.
3. **Given** I don't own the chat, **when** I archive it, **then** it leaves my list only, with no
   question.
4. **Given** the owner archived a chat for everyone, **when** I look in Archived, **then** I can read
   it there, and only the owner can restore it for all.
