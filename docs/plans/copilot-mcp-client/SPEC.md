# Spec: Copilot as MCP client (phase 1)

Phase 1 only: shared and personal sign-in, read tools, fixed servers on agents. User-added
servers, writes and the sharing policy are later phases (see [FEASIBILITY.md](FEASIBILITY.md#phasing)).

> [!IMPORTANT]
> **6 guesses need your OK.**
>
> 1. **Limits:** 30 seconds per call, results cut at 50,000 characters, 40 allowed tools per
>    server, tool names cut to 64 characters including the prefix.\
>    *If not:* each becomes a setting with these as defaults.
> 2. **Read tools are retried once,** after 1 second, on a timeout, a connection error or a
>    5xx. Never on a 4xx.\
>    *If not:* no retries in phase 1.
> 3. **Images and audio in results are dropped** and replaced with "[image omitted]". Links and
>    text go to the model.\
>    *If not:* images go to providers that accept them.
> 4. **Private addresses are refused unless `AllowPrivateAddresses` is on.** It is off by
>    default and meant for local development only.\
>    *If not:* no switch, and local testing needs a tunnel.
> 5. **"My connections" is a user profile app** (the CMS's `userProfileApp` extension). The
>    popup from it is not yet proven on v17.\
>    *If not:* connect only from the chat card.
> 6. **The Activity view shows the last 100 calls,** newest first, with no filters.\
>    *If not:* a paged, filtered list (bigger job).

## Endpoints

Base path: `/umbraco/ai/management/api/v1/mcp-servers`. Admin routes need the new
"Manage MCP servers" right (`Uai.McpServer.Manage`, policy `ManageMcpServersAI`). Read routes
stay open to AI section users, so the agent's server picker works. "Editor" routes need only a
backoffice user.

**`GET /`** admin, paged list
- **200** `{ total, items: [{ id, alias, name, url, signInMode, isActive, status, toolCount }] }`
  where `status` is `connected`, `needsReconnecting`, `notConnected` or `toolListChanged`

**`GET /{idOrAlias}`** admin
- **200** server with `hasClientSecret` and `hasStaticToken` booleans, never the values
- **404** not found

**`POST /`** admin, create
- **201** `Location` header
- **400** alias taken, URL not `https://` (or private address, see R14)

**`PUT /{idOrAlias}`** admin. Empty `clientSecret`/`staticToken` keep the stored value;
`clearClientSecret: true` removes it
- **200**
- **400** as create

**`DELETE /{idOrAlias}`** admin
- **200** also removes every sign-in and pending sign-in for it

**`POST /{idOrAlias}/tools/refresh`** admin, reads the live tool list
- **200** `{ tools: [{ name, description, inputSchema, access, isAllowed, changed, takesFreeText }] }`
- **409** the server needs a shared sign-in or static token first
- **502** the server didn't answer; body names the reason

**`GET /{idOrAlias}/sign-ins`** admin
- **200** `[{ id, userKey, userName, accountLabel, status, connectedAt }]`; shared row has `userKey: null`

**`DELETE /{idOrAlias}/sign-ins/{signInId}`** admin, disconnect anyone
- **200**

**`POST /{idOrAlias}/connect`** admin for shared mode, editor for per-user mode
- **200** `{ authorizationUrl }`
- **403** per-user server and the user's groups don't allow it; or shared server and not admin
- **409** server is inactive, or `AuthType` isn't OAuth

**`GET /{idOrAlias}/calls`** admin
- **200** last 100 `[{ toolName, userName, signInKind, startedAt, durationMs, outcome, errorMessage }]`

**`GET /my-connections`** editor
- **200** `[{ serverId, alias, name, status, accountLabel, isPaused }]` for per-user servers the user's groups allow

**`PUT /my-connections/{serverId}/paused`** editor, body `{ isPaused: bool }`
- **200** sets the pause on the caller's own sign-in
- **404** the caller has no sign-in for this server

**`DELETE /my-connections/{serverId}`** editor
- **200** removes the caller's own sign-in only

**`GET /umbraco/ai/mcp/callback?state&code`** anonymous
- **200** HTML: "Connected" (posts `uai-mcp-connected` to the opener and closes) or "Sign-in
  failed" with a plain reason. Never shows tokens or the state.

Agent endpoints gain `mcpServerAliases: string[]` on the standard config. Server endpoints
carry `allowedUserGroupIds: string[]`, the same field and shape as agents.

## Settings

```json
{
  "Umbraco": {
    "AI": {
      "Agent": {
        "Mcp": {
          "AllowPrivateAddresses": false,
          "CallTimeoutSeconds": 30,
          "MaxResultCharacters": 50000,
          "CallRetentionDays": 30
        }
      }
    }
  }
}
```

## Rules

**Servers**

- **R1** URL must be `https://`. `http://` is allowed only when `AllowPrivateAddresses` is on.
- **R2** Alias is unique, lowercase letters, digits and dashes, up to 30 characters, so the
  tool prefix stays short. `connect` is reserved (see R24).
- **R3** Client secret and static token are write-only. No response or version snapshot
  carries them.
- **R4** Changing the URL marks every sign-in for the server `NeedsReconnecting` and clears
  the registered client. Their tokens are never sent to the new URL.
- **R5** Saving a server as Inactive (the header's Active/Inactive switch, as on agents and
  prompts) stops new calls at once, including in chats already running. A call already in
  flight finishes.
- **R5a** A server's user group list works exactly like an agent's: empty means everyone; a
  deleted group stays on the list and matches no one; a non-admin can only add or remove
  groups they belong to.
- **R5b** Upgrade grants "Manage MCP servers" to every user group that has the AI section,
  like the other AI rights.

**Tools**

- **R6** Only tools on the allowlist with access Read reach a run. Write and unset tools never
  do in phase 1.
- **R7** The allowlist is by tool name. When the live description differs from the approved
  one, that tool is left out of runs and the server shows "Tool list changed" until an admin
  approves the new text.
- **R8** Tools whose input takes free text or a URL show a "Sends free text" tag in the
  Tools view, with the hint "Can send data out of Umbraco".
- **R9** Tool names reach the model as `<alias>_<tool>`, cut to 64 characters. Two allowed
  tools that collide after cutting are refused on save.
- **R10** Every schema is simplified before any provider sees it: root forced to an object,
  `$ref`, `oneOf`, `anyOf`, `allOf`, `patternProperties` and format keywords removed, unknown
  keywords dropped. A tool whose schema can't be simplified is left out and logged.

**Runs**

- **R11** A run gets a server only if: the server is active; it's on the agent's
  `mcpServerAliases`; the acting user can use it (its user group list is empty, or they're in
  one of its groups; skipped for runs with no acting user); and there is a usable sign-in
  that the acting user hasn't paused.
  The agent's own user group check runs first, as today.
- **R12** Per-user servers need the acting user's own sign-in. A run with no acting user never
  gets them.
- **R12a** A user can pause a per-user server they're signed in to. Paused, it's left out of
  their runs with no connect card, and the sign-in is kept. Disconnecting removes the pause
  with the sign-in. Shared servers can't be paused.
- **R13** A server that is down, slow or refuses the token is left out for that run (when
  listing) or returns "Source unavailable: <server name>" as the tool result (when calling).
  The turn never fails because of a server.
- **R14** Requests to private, loopback, link-local and cloud metadata addresses are refused,
  after DNS lookup and on every redirect, unless `AllowPrivateAddresses` is on.
- **R15** Results over the limit are cut, ending with "[Result cut at 50,000 characters]".
- **R16** On a 401 the token is refreshed once and the call retried once. A second 401 marks
  the sign-in `NeedsReconnecting`.
- **R17** Only one web server refreshes a sign-in at a time. A refresh that fails with
  `invalid_grant` marks it `NeedsReconnecting`; other failures leave it as it was.
- **R18** No sampling or elicitation is offered to servers.

**Sign-in**

- **R19** A pending sign-in lasts 10 minutes and works once. A second use, or a use after
  expiry, shows "Sign-in failed: this link has expired. Start again."
- **R20** The callback completes only for the user and server in the pending row. Any backend
  server can complete it (no in-memory state).
- **R21** `invalid_client` from the service clears the stored client; the next Connect
  registers again.
- **R22** When a user is deleted or disabled, their sign-ins are removed.

**Chat**

- **R23** Each MCP tool call shows its source label ("HubSpot") on the tool chip, live and
  after reopening a Workspace chat. A renamed or deleted server keeps the label it had.
- **R24** When an agent has a per-user server the sender hasn't connected (and hasn't paused), the run gets one
  stand-in tool for it, `connect_<alias>`, instead of the server's tools. The connect card
  shows only when the model calls it. The model is told the user has been asked to connect,
  and answers the rest of the question without that server.
- **R24a** After connecting, the card shows "Connected". The user reruns the turn with the
  message's existing retry, and the new run has the server's tools. The card adds no retry of
  its own.
- **R25** The Workspace share warning appears when any message has an MCP result, and lists
  each source with who fetched it ("HubSpot, fetched by Anna").

**Audit**

- **R26** Each call writes a row when it starts and completes it when it ends, including when
  the turn is cancelled. Rows hold no arguments and no results.
- **R27** MCP results are not stored in AI request snapshots.

## MCP servers list

Opens from AI › Add-ons › MCP servers.

![MCP servers list](./mockups/mcp-servers-collection.png)

[Mockup source](./mockups/mcp-servers-collection.html)

| When | The screen |
|---|---|
| No servers | Empty state: "Add an MCP server to give agents data from outside Umbraco", Create button |
| Click a row | Opens the server editor |
| Load fails | Standard collection error |

## MCP server editor

Opens from a row in the list, or Create.

![Server details](./mockups/mcp-server-details.png)

[Mockup source](./mockups/mcp-server-details.html)

| When | The screen |
|---|---|
| Save with a bad URL | Validation message on the URL property (R1, R14) |
| Auth type None or Static token | Client ID, secret and Connect are hidden |
| URL changed and saved | Confirm dialog: "Everyone connected to this server will need to connect again" (R4) |
| Delete | Confirm dialog naming how many people are connected |
| No "Manage MCP servers" right | MCP servers isn't in the menu (same condition as other AI areas) |

### Tools view

![Server tools](./mockups/mcp-server-tools.png)

[Mockup source](./mockups/mcp-server-tools.html)

| When | The screen |
|---|---|
| Not yet connected (shared) | "Connect the shared account to load tools", Connect button |
| Refresh | Reloads the live list; new tools arrive unticked and unflagged |
| A description changed | Row tagged "Changed", old and new text, "Approve" (R7) |
| Server doesn't answer | Error box with the reason; the saved allowlist stays |

### Connections view

![Server connections](./mockups/mcp-server-connections.png)

[Mockup source](./mockups/mcp-server-connections.html)

| When | The screen |
|---|---|
| Shared mode | Only the "Shared account" box: "Connected as …", Reconnect, Disconnect |
| Per-user mode | Only the "People connected" box: one row per person, Disconnect on each |
| Sign-in fails | Toast with the plain reason from the callback |

### Activity view

![Server activity](./mockups/mcp-server-activity.png)

[Mockup source](./mockups/mcp-server-activity.html)

No arguments or results are shown (R26). Empty: "No calls yet".

## Agent: MCP servers box

On the agent's Governance view, under Tool Permissions.

![Agent MCP servers](./mockups/agent-mcp-servers.png)

[Mockup source](./mockups/agent-mcp-servers.html)

| When | The screen |
|---|---|
| Add | Picker sidebar listing active servers |
| A per-user server's description | "Each person signs in once; then their chats use it" |
| A saved alias has no server (after Deploy) | Item shows "Not found on this site", stays saved |

## Chat: source label and connect card

In the Copilot sidebar and Workspace chat.

![Chat with MCP](./mockups/chat-mcp.png)

[Mockup source](./mockups/chat-mcp.html)

The last box is the same card after Connect, not a second card. Rerunning uses the reply's
existing retry.

| When | The screen |
|---|---|
| The model needs an unconnected server | A "Connect HubSpot CRM" tool chip, then the card below it |
| Connect clicked | Popup opens; card shows a loader until connected, then "Connected. Use retry on the reply to try again." |
| The question doesn't need the server | No card |
| Popup blocked | Card says "Your browser blocked the sign-in window" with a link that opens it in a tab |
| Server unavailable | Tool chip in error state, label "HubSpot unavailable" |

## My connections

User menu › profile › My connections.

![My connections](./mockups/my-connections.png)

[Mockup source](./mockups/my-connections.html)

Lists per-user servers the user's groups allow. Connect, Disconnect and "Use in chats" act on
the user's own sign-in only. "Use in chats" shows only when connected; turning it off pauses
the server for them (R12a). Empty: "No services need your sign-in".

## Workspace share warning

![Share warning](./mockups/share-warning.png)

[Mockup source](./mockups/share-warning.html)

Shown beside the existing attachments warning (R25). Sources come from the saved labels, so a
deleted server still shows by its old name.

## Targets

- Adding MCP tools to a run adds under 300 ms on top of the servers' own `tools/list` time, with
  the client and tool list cached per user per server for 5 minutes.
- A run with five MCP servers configured and one down still starts within the call timeout.
- Every new screen works by keyboard alone and labels each icon-only button.
