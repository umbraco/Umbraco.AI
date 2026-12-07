# Brief: Collaborative conversations

Copilot Workspace chats are single-person today: the read-only share we shipped lets a colleague
*look* at a chat, but not take part in it. Backoffice users want to work through a problem with
the AI together, in one chat or across a whole project, and see each other's messages and the
AI's replies as they happen. This adds a third "Collaborative" option to the existing share,
beside Snapshot and Live.

> [!IMPORTANT]
> **11 guesses need your OK.**
>
> 1. Ships on v18 and v17 together, like read-only sharing did.\
>    *If not:* v18 first, v17 port decided later.
> 2. Projects can be shared too, with the same three options. Today only conversations can.\
>    *If not:* projects only ever share as Collaborative.
> 3. The owner can't just leave: they hand ownership to another member, then leave. An owner
>    with no other members "leaves" by deleting, as today.\
>    *If not:* the owner leaves and ownership passes automatically (e.g. to the longest-standing
>    member), or the owner can't leave at all.
> 4. Any member can attach context and resources. Each one shows who added it. A member can
>    remove what they added; the owner can remove anything. Project instructions stay
>    owner-only.\
>    *If not:* only the owner attaches things, and members just see them.
> 5. Someone who leaves loses access at once. Their messages and attachments stay, with their
>    name. The owner can add them back later.\
>    *If not:* their attachments go when they leave, or their messages are anonymised.
> 6. In a shared project, every member sees every chat in it, including ones other members
>    start. Who's in a project chat is set by the project, so you leave the project, not one of
>    its chats.\
>    *If not:* project members can leave single chats, or each chat keeps its own member list.
> 7. Everyone watching sees the AI's reply stream in as it's written, not only once it's done.
>    "Sam is typing…" shows while someone is writing a message.\
>    *If not:* others see the reply when it finishes.
> 8. One reply runs at a time. While one runs, other members can type but not send.\
>    *If not:* messages queue, or runs happen side by side.
> 9. Tool approval prompts and tools that run in the browser go only to the person who sent
>     the message. Others see that the run is waiting on them.\
>     *If not:* any member can approve, which breaks the "sender's permissions only" rule.
> 10. Your own messages keep today's look. Everyone else's get their name and a different
>     background colour, placed like the agent name is today. People added get the same email
>     and "Shared with me" entry as read-only sharing.\
>     *If not:* name only, no colour change; in-app notice only, no email.
> 11. If the sender hasn't connected an MCP server the chat uses (or can't use it), its tools
>     are left out of their run. They never borrow the owner's or another member's connection.\
>     *If not:* the run is refused and the sender is asked to connect first.

## Why now
- Collaboration was always the plan after read-only sharing.
- We want to show it at Codegarden 2027.

## Done when
- When sharing a chat, the owner can pick Collaborative as well as Snapshot or Live. Only the
  owner can add or remove people.
- Any member can send messages into a collaborative chat. In a collaborative project, any member
  can start a chat, and it's shared with every project member straight away.
- Every member sees every message and every AI reply, with the sender's name beside each human
  message.
- Members see who is typing.
- Every member sees all context, resources and tools attached to the chat or project.
- Every run, tool call, MCP tool call and data lookup uses only the permissions of the person
  who sent that message, never the owner's or another member's.
- A member can leave a chat or project, and it disappears from their lists.

## Must work with
- The read-only share already on `v18/dev` and `v17/dev` (`AIConversationShare`, Snapshot / Live,
  "Shared with me", the context panel's "Shared with" section). Collaborative is a new option in
  it, not a separate feature.
- Copilot Workspace conversations and projects (`Umbraco.AI.Agent.Copilot.Workspace`).
- SQL Server and SQLite.
- The MCP client support being added to Umbraco.AI (agents calling tools on external MCP
  servers). It isn't built yet, so the two features have to agree on how an MCP call knows who
  sent the message.
- Umbraco CMS 18 and 17 (see guess 1).

## Unknowns
- **How other members get live updates.** Today a reply streams back as SSE only on the
  sender's own `POST /conversations/{id}/stream-agui` request, so no one else has a connection to
  receive it. The CMS already registers SignalR, so a hub of our own is cheap to add: core's
  `BackofficeHub` is just a `Hub` with `[Authorize(Policy = BackOfficeAccess)]`, and extensions
  get the client from `@umbraco-cms/backoffice/external/signalr`. Core's own server-events hub
  isn't enough on its own: a `ServerEvent` carries no payload, so it can't carry reply text.
  `feature-design` decides whether SignalR only fans out to other members or replaces SSE for
  every chat.
- **Load-balanced backoffice.** The sender's run happens on one server; a member's SignalR
  connection may be on another. Check whether this needs a backplane or sticky sessions, and how
  the CMS documents it.
- **Who sent a message and who added an attachment.** `AIMessage` stores the `AgentId` but no
  sender, and attachments store no contributor. Existing rows need a default (the owner).
  Conversation `ContextIds` are a plain JSON list of ids, so they have nowhere to hold a
  contributor yet; `Resources` are a child table and do.
- **Attachments the sender can't see.** Content and media resources are fetched at run time with
  the sender's own browse permission (`ContentResourceType`, `MediaResourceType`), so a member
  never gets a page into their run that they couldn't open. Check the other resource types
  (text, brand voice, uploaded files) and reusable contexts, which have no such check. Earlier
  replies in the history can still quote content the sender can't open, as with read-only
  sharing.
- **MCP calls under the sender's identity.** Our own tools and content lookups find the sender
  from the run's request. An MCP server only knows whatever credential we send it. If that's one
  shared key or API user per server (what `docs/ideas/mcp-server-integration.md` sketches for the
  Umbraco Developer MCP server), every member's call looks the same to the server, which breaks
  the rule. Check whether MCP connections need to be per user (e.g. each user's own OAuth
  token), and what a member sees when a chat uses a server they haven't connected.
- **Two people sending at once** into one conversation history (see guess 8).

## Not doing
- **Running anything with another person's permissions.** Every run uses only the sender's
  rights, whoever owns the chat or attached the context.
- **A separate sharing feature.** Collaborative is a mode of the existing share.
