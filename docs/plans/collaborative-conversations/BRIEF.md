# Brief: Collaborative conversations

Copilot Workspace chats are single-person today: the read-only share we shipped lets a colleague
*look* at a chat, but not take part in it. Backoffice users want to work through a problem with
the AI together, in one chat or across a whole project, and see each other's messages and the
AI's replies as they happen. This adds a Collaborative option to the existing share, beside the
two read-only ones.

## Why now
- Collaboration was always the planned next step after read-only sharing.
- We want to show it at Codegarden 2027.

## Done when
- When sharing a chat or a project, the owner can pick Collaborative as well as the read-only
  options. Only the owner can add or remove people.
- Any member can send messages into a collaborative chat. In a collaborative project, any member
  can start a chat, and every project member sees it, including chats other members start.
- Every member sees every message and every AI reply as it streams, with the sender's name and
  an Umbraco pink background on messages from anyone but them.
- Members see who is typing.
- One reply runs at a time. A message sent while another reply runs waits in a queue that
  everyone can see, and runs when its turn comes. Like Claude's queued messages, it lives in the
  sender's open tab: closing the tab drops it. The sender can delete it, or edit it, which takes
  it out of the queue and puts its text back in the message box.
- Every member sees all context, resources and tools attached to the chat or project. Any member
  can attach more; each shows who added it. A member can remove what they added; the owner can
  remove anything. Project instructions stay owner-only.
- Every run, tool call and data lookup uses only the permissions of the person who sent that
  message, never the owner's or another member's. MCP tool calls use the sender's own sign-in, or
  the server's shared sign-in if the sender's user group is allowed to use that server. Tool approval prompts and tools
  that run in the browser go only to the sender.
- A member can leave a chat or project. They lose access at once; their messages and
  attachments stay, with their name. The owner can add them back later. In a project, you leave
  the project, not one of its chats.
- The owner can only leave by handing ownership to a collaborator first. Separately, the owner
  can stop sharing, which removes everyone and keeps the chat or project as theirs.
- People added get the same email and "Shared with me" entry as read-only sharing.

## Must work with
- The read-only share already on every dev line (`AIConversationShare`, "Shared with me", the
  context panel's "Shared with" section). Collaborative is a new option in it, not a separate
  feature.
- Copilot Workspace conversations and projects (`Umbraco.AI.Agent.Copilot.Workspace`).
- The MCP client support being added to Umbraco.AI. Both features have to agree on how an MCP
  call knows who sent the message.
- SQL Server and SQLite.
- Umbraco CMS 17, 18 and 19, shipped on all three at the same time.

## Unknowns
- **How other members get live updates.** Today a reply streams back as SSE only on the
  sender's own request. Core's SignalR server-events hub carries no payload, so it can't carry
  reply text. `feature-design` picks the channel.
- **Load-balanced backoffice.** The sender's run happens on one server; a member may be
  connected to another.
- **Who sent a message and who added an attachment.** Neither is stored today; existing rows
  need a default (the owner).
- **Attachments the sender can't see.** Content and media resources are fetched with the
  sender's own browse permission, so they're left out of a run the sender couldn't read. Other
  resource types and reusable contexts have no such check. Earlier replies can still quote
  content the sender can't open, as with read-only sharing. On v19, knowledge sets come with the
  agent, which only the owner picks; a search during a member's run must run as that member.
- **MCP calls under the sender's identity.** An MCP server only knows the credential we send.
  Settled 22-12-2026: a server has either a personal sign-in per user or one shared sign-in.
  With a shared one, the outside system sees every member as the same account; our own audit log
  still records who sent the message.

## Not doing
- **Running anything with another person's permissions.** Every run uses only the sender's
  rights, whoever owns the chat or attached the context. A shared MCP sign-in is not an
  exception: an admin sets it up for everyone allowed to use that server.
- **A separate sharing feature.** Collaborative is a mode of the existing share.
