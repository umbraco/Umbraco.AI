# Brief: Collaborative conversations

Copilot Workspace chats are single-person today: the read-only share we shipped lets a colleague
*look* at a chat, but not take part in it. Backoffice users want to work through a problem with
the AI together, in one chat or across a whole project, and see each other's messages and the
AI's replies as they happen.

> [!IMPORTANT]
> **2 open questions and 9 guesses need you.**
>
> 1. **Open:** why now? Nothing given yet (a customer ask, a demo, the next step after
>    read-only sharing?).
> 2. **Open:** what happens to the read-only share we already shipped (Snapshot / Live,
>    "Shared with me")?\
>    *Options:* keep it beside collaboration (two ways to share) · keep Snapshot as the
>    read-only option and fold Live into collaboration · replace it entirely.
> 3. Ships on v18 and v17 together, like read-only sharing did.\
>    *If not:* v18 first, v17 port decided later.
> 4. The owner can't just leave: they hand ownership to another member, then leave. An owner
>    with no other members "leaves" by deleting, as today.\
>    *If not:* the owner leaves and ownership passes automatically (e.g. to the longest-standing
>    member), or the owner can't leave at all.
> 5. Only the owner adds or removes context, resources and project instructions. Members see
>    all of them.\
>    *If not:* any member can attach things too, and each attachment shows who added it.
> 6. Someone who leaves loses access at once. Their messages stay in the chat with their name.
>    The owner can add them back later.\
>    *If not:* their messages are removed or anonymised.
> 7. In a shared project, every member sees every chat in it, including ones other members
>    start. Who's in a project chat is set by the project, so you leave the project, not one of
>    its chats.\
>    *If not:* project members can leave single chats, or each chat keeps its own member list.
> 8. Everyone watching sees the AI's reply stream in as it's written, not only once it's done.
>    "Sam is typing…" shows while someone is writing a message.\
>    *If not:* others see the reply when it finishes (simpler, see the first unknown).
> 9. One reply runs at a time. While one runs, other members can type but not send.\
>    *If not:* messages queue, or runs happen side by side.
> 10. Tool approval prompts and tools that run in the browser go only to the person who sent
>     the message. Others see that the run is waiting on them.\
>     *If not:* any member can approve, which breaks the "sender's permissions only" rule.
> 11. Your own messages keep today's look. Everyone else's get their name and a different
>     background colour, placed like the agent name is today. People added get the same email
>     and "Shared with me" entry as read-only sharing.\
>     *If not:* name only, no colour change; in-app notice only, no email.

## Why now
- See open question 1.

## Done when
- The owner of a chat or project adds named backoffice users as members, and can remove them.
  No one else can add people.
- Any member can send messages into a shared chat. In a shared project, any member can start a
  chat, and it's shared with every project member straight away.
- Every member sees every message and every AI reply, with the sender's name beside each human
  message.
- Members see who is typing.
- Every member sees all context, resources and tools attached to the chat or project.
- Every run, tool call and data lookup uses only the permissions of the person who sent that
  message, never the owner's or another member's.
- A member can leave a chat or project, and it disappears from their lists.

## Must work with
- Copilot Workspace conversations and projects (`Umbraco.AI.Agent.Copilot.Workspace`) and the
  read-only share already on `v18/dev` and `v17/dev`.
- SQL Server and SQLite.
- Umbraco CMS 18 and 17 (see guess 3).

## Unknowns
- **How other members get live updates.** Today a reply streams back as SSE only on the
  sender's own `POST /conversations/{id}/stream-agui` request, so no one else has a connection to
  receive it. Umbraco ships a SignalR hub on both v17 and v18 (`IServerEventRouter`, with
  `NotifyUserAsync(serverEvent, userKey)` to reach one user's open backoffice tabs), but a
  `ServerEvent` carries only `EventType`, `EventSource` and a `Key`, no payload. That's enough for
  "chat X changed" or "user Y is typing", not for streaming reply text. `feature-design` has to
  choose: signal over core SignalR and refetch, our own hub with payloads, or a second SSE
  endpoint members subscribe to.
- **Load-balanced backoffice.** Core tracks SignalR connections per server in memory. Check
  whether a member on another server gets events, or whether this needs a backplane or sticky
  sessions.
- **Attachments vs "sender's permissions only".** Tools already run inside the sender's request.
  But a chat's context and resources go into every run's prompt, so a member could ask the AI
  about a page they can't open themselves. Read-only sharing accepted this with a warning to the
  owner; check that's still acceptable when members can ask questions, not just read.
- **Who sent a message.** `AIMessage` stores the `AgentId` but no sender user, so existing
  messages have no author. Old messages need a sensible default (the owner).
- **Two people sending at once** into one conversation history (see guess 9).

## Not doing
- **Running anything with another person's permissions.** Every run uses only the sender's
  rights, whoever owns the chat or attached the context.
