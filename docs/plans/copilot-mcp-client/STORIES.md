# Stories: Copilot as MCP client (phase 1)

**10 stories, 84 criteria.** Story ids are used by `PLAN.md` and the spec files, so never
renumber them.

> [!IMPORTANT]
> **2 guesses need your OK.**
>
> 1. **The open design guesses are written in as if agreed:** the limits (30 s, 50,000
>    characters, 40 tools, 64-character names), one retry on read tools, images dropped,
>    `AllowPrivateAddresses`, My connections as a profile app, the last 100 calls, the fourth
>    call table, the `CUSTOM` source event, `ModelContextProtocol.Core`, and server rows read
>    per call. See the callouts in [SPEC.md](SPEC.md) and [ARCHITECTURE.md](ARCHITECTURE.md).\
>    *If not:* the criteria naming them change, and so do their specs.
> 2. **Ready and Done below are the usual starting points,** not yet agreed with the team.\
>    *If not:* edit them; nothing else changes.

**Servers (admin)**

- [MCP-1](#mcp-1-add-and-edit-an-mcp-server) Add and edit an MCP server, 13 criteria
- [MCP-2](#mcp-2-control-who-manages-and-uses-servers) Control who manages and uses servers, 7 criteria
- [MCP-3](#mcp-3-connect-a-shared-account) Connect a shared account, 12 criteria
- [MCP-4](#mcp-4-choose-which-tools-a-server-offers) Choose which tools a server offers, 10 criteria

**Runs**

- [MCP-5](#mcp-5-give-an-agent-mcp-servers) Give an agent MCP servers, 11 criteria
- [MCP-6](#mcp-6-mcp-calls-fail-safely) MCP calls fail safely, 11 criteria
- [MCP-7](#mcp-7-see-every-mcp-call) See every MCP call, 6 criteria

**Personal sign-in**

- [MCP-8](#mcp-8-connect-my-own-account-from-chat) Connect my own account from chat, 6 criteria
- [MCP-9](#mcp-9-manage-my-connections) Manage my connections, 6 criteria

**Chat**

- [MCP-10](#mcp-10-see-where-outside-data-came-from) See where outside data came from, 2 criteria

<details>
<summary>Ready and Done</summary>

**Ready:** role, capability and value are stated and not hollow; Given/When/Then criteria
cover the happy path; out of scope is explicit; the story passes INVEST.

**Done:** every criterion passes as an executable spec (from `bdd-specs`), sad paths
included; the reviewer gate passes; the screen matches its mockup in a smoke test on the
demo site.

</details>

---

## MCP-1: Add and edit an MCP server

As an **admin with the "Manage MCP servers" right**,
I want to add an outside MCP server once, with its address and how Umbraco signs in to it,
so that agents can use its data without each editor setting it up.

Out of scope: Deploy of servers (phase 4), version history for servers.

**Happy path**

AC1 — List servers
  Given two saved servers
  When  the admin opens AI › Add-ons › MCP servers
  Then  both servers are listed with their name, status and tool count

AC2 — Empty list
  Given no saved servers
  When  the admin opens the MCP servers list
  Then  the empty state "Add an MCP server to give agents data from outside Umbraco" shows with a Create button

AC3 — Create a server
  Given a name, the alias `analytics`, an `https://` address and OAuth sign-in
  When  the admin saves
  Then  `POST /mcp-servers` answers 201 with a `Location` header

AC4 — Secrets are write-only
  Given a server saved with a client secret
  When  any server endpoint returns it
  Then  the response has `hasClientSecret: true` and never the secret itself

AC5 — Empty secret keeps the stored one
  Given a server with a stored client secret
  When  the admin saves it with an empty `clientSecret`
  Then  the stored secret is unchanged

AC6 — Clear a secret
  Given a server with a stored client secret
  When  the admin saves it with `clearClientSecret: true`
  Then  the stored secret is removed

AC7 — Inactive stops calls at once
  Given a chat that has already loaded a server's tools
  When  the admin saves the server as Inactive and the model then calls one of its tools
  Then  the model gets "Source unavailable: <server name>"

AC8 — Delete removes sign-ins
  Given a server with a shared sign-in, two personal sign-ins and one pending sign-in
  When  the admin deletes the server
  Then  the server, its sign-ins and its pending sign-in are all gone

**Sad path**

AC9 — Address must be https
  Given the address `http://analytics.example.com/mcp` and `AllowPrivateAddresses` off
  When  the admin saves
  Then  the save is refused with a validation message on the address

AC10 — Alias must be unique
  Given a saved server with the alias `analytics`
  When  the admin saves another server with the alias `analytics`
  Then  the save is refused with "alias taken"

AC11 — Alias format and reserved word
  Given the alias `connect`
  When  the admin saves
  Then  the save is refused, because `connect` is reserved

AC12 — Changing the address resets sign-ins
  Given a server with a connected shared sign-in and a registered client
  When  the admin changes the address and saves
  Then  the sign-in is marked `NeedsReconnecting`

AC13 — Changing the address clears the registered client
  Given a server with a registered client
  When  the admin changes the address and saves
  Then  the stored client ID is cleared

## MCP-2: Control who manages and uses servers

As an **admin**,
I want MCP servers to use the same rights and user group limits as agents and prompts,
so that I set them up the way I already know and only the right people get outside data.

Out of scope: per-group server rules on an agent (rejected in design).

**Happy path**

AC1 — Upgrade grants the right
  Given a user group with the AI section before upgrade
  When  the site upgrades
  Then  the group has `Uai.McpServer.Manage`

AC2 — Empty group list means everyone
  Given a server with an empty user group list
  When  any backoffice user's run checks it
  Then  the user can use it

AC3 — Listed groups only
  Given a server limited to the Marketing group
  When  a user who isn't in Marketing runs an agent that lists the server
  Then  the run gets none of the server's tools

AC4 — Read routes stay open for the picker
  Given a user with the AI section but without `Uai.McpServer.Manage`
  When  the agent editor loads the server picker
  Then  the active servers are listed

**Sad path**

AC5 — Writes need the right
  Given a user without `Uai.McpServer.Manage`
  When  they call `POST /mcp-servers`
  Then  the API answers 403

AC6 — Menu hidden without the right
  Given a user without `Uai.McpServer.Manage`
  When  they open the AI section
  Then  MCP servers isn't in the menu

AC7 — Deleted group matches no one
  Given a server limited to one group that is then deleted
  When  any user's run checks the server
  Then  no one can use it

## MCP-3: Connect a shared account

As an **admin**,
I want to sign Umbraco in to a server once with a shared service account,
so that every allowed chat can read that service without each person signing in.

Out of scope: pasting tokens for OAuth servers; client credentials grant.

**Happy path**

AC1 — Start a shared sign-in
  Given an active OAuth server in shared mode
  When  the admin clicks Connect
  Then  `POST /connect` answers with an `authorizationUrl` that carries PKCE S256 and the `resource` parameter

AC2 — Discovery and registration
  Given a server that publishes protected resource and authorization server metadata, with dynamic client registration
  When  the admin connects for the first time
  Then  the registered client ID is stored on the server

AC3 — Complete the sign-in
  Given a pending sign-in started by the admin
  When  the service redirects to `/umbraco/ai/mcp/callback` with a valid state and code
  Then  a shared sign-in row is stored with encrypted tokens and status Connected

AC4 — Popup reports back
  Given the callback succeeded
  When  the callback page loads
  Then  it posts `uai-mcp-connected` to the backoffice origin

AC5 — Connections view, shared mode
  Given a connected shared sign-in
  When  the admin opens the Connections view
  Then  only the "Shared account" box shows, with "Connected as …", Reconnect and Disconnect

AC6 — Any web server can finish
  Given a sign-in started on one web server
  When  the callback lands on another web server sharing the database
  Then  the sign-in completes

AC7 — Static token
  Given a server set to Static token with a token saved
  When  a run uses the server
  Then  requests carry that token

**Sad path**

AC8 — Link used twice
  Given a pending sign-in that has already completed
  When  the callback is called again with the same state
  Then  the page shows "Sign-in failed: this link has expired. Start again."

AC9 — Link expired
  Given a pending sign-in started 11 minutes ago
  When  the callback is called
  Then  the page shows "Sign-in failed: this link has expired. Start again."

AC10 — Callback never leaks secrets
  Given any callback result
  When  the page renders
  Then  it contains no token and no state

AC11 — Forgotten client registers again
  Given a stored client the service no longer knows
  When  the token request returns `invalid_client`
  Then  the stored client is cleared, so the next Connect registers again

AC12 — Shared connect needs the right
  Given a shared-mode server
  When  a user without `Uai.McpServer.Manage` calls `/connect`
  Then  the API answers 403

## MCP-4: Choose which tools a server offers

As an **admin**,
I want to see a server's tools and approve which read tools reach agents,
so that only tools I've checked can pull data into a chat.

Out of scope: write tools (phase 2).

**Happy path**

AC1 — Load the live list
  Given a connected server
  When  the admin clicks "Refresh tool list"
  Then  every live tool is listed with its description and access

AC2 — New tools arrive off
  Given a tool the server didn't offer before
  When  the list is refreshed
  Then  the tool shows "New", unticked, with access "Not set"

AC3 — Only allowed read tools reach a run
  Given three tools: one allowed Read, one allowed Write, one allowed with access not set
  When  a run loads the server
  Then  only the Read tool is added

AC4 — Free-text tools are tagged
  Given a tool whose input has a free-text string or a URL
  When  the Tools view shows it
  Then  it has the "Sends free text" tag

AC5 — Approve a changed description
  Given a tool marked "Changed"
  When  the admin clicks "Approve new text" and saves
  Then  the tool reaches runs again

**Sad path**

AC6 — Changed description is held back
  Given an allowed tool whose live description no longer matches the approved one
  When  a run loads the server
  Then  that tool is left out

AC7 — Server shows the change
  Given an allowed tool whose live description changed
  When  the admin opens the list
  Then  the server's status is "Tool list changed"

AC8 — Name collision refused
  Given two allowed tools whose names are the same after the `<alias>_` prefix and the 64-character cut
  When  the admin saves
  Then  the save is refused

AC9 — Refresh before connecting
  Given a shared server with no sign-in
  When  the admin refreshes the tool list
  Then  the API answers 409

AC10 — Server doesn't answer
  Given a server that times out
  When  the admin refreshes the tool list
  Then  the saved allowlist is unchanged

## MCP-5: Give an agent MCP servers

As an **admin who manages agents**,
I want to pick which MCP servers an agent can use,
so that its chats can answer with data from those services, and from nothing else.

Out of scope: "Allow personal MCP connections" (later phase).

**Happy path**

AC1 — Pick servers on the agent
  Given two active servers
  When  the admin adds both in the agent's Governance › MCP servers box and saves
  Then  the agent's `mcpServerAliases` holds both aliases

AC2 — Shared server tools reach a run
  Given an agent listing a connected shared server, and a user its groups allow
  When  the user chats with the agent
  Then  the model is offered the server's allowed read tools, named `<alias>_<tool>`

AC3 — Tool call reaches the server
  Given a run with `analytics_run_report`
  When  the model calls it
  Then  the text result of the server's `run_report` goes back to the model

AC4 — Schemas are simplified
  Given a tool whose input schema uses `$ref` and `oneOf`
  When  the tool is offered to the model
  Then  its schema has neither keyword and its root is an object

AC5 — Every route gets the tools
  Given an agent listing a shared server
  When  the agent runs from Automate
  Then  the run gets the server's tools

AC6 — Background runs get shared servers only
  Given an agent listing a per-user server
  When  it runs from Automate
  Then  the run gets no tools and no stand-in tool for that server

AC7 — Missing server after Deploy
  Given an agent whose list has an alias with no server on this site
  When  the admin opens the agent's Governance view
  Then  the item shows "Not found on this site"

AC8 — Aliases travel with the agent
  Given an agent with `mcpServerAliases` set
  When  it is deployed to another environment
  Then  the target agent has the same aliases

**Sad path**

AC9 — Not on the list, not in the run
  Given an active, connected server the agent doesn't list
  When  a user chats with the agent
  Then  none of that server's tools are offered

AC10 — Inactive servers are skipped
  Given an agent listing an inactive server
  When  a user chats with the agent
  Then  none of its tools are offered

AC11 — Picker lists only active servers
  Given one active and one inactive server
  When  the admin opens the agent's server picker
  Then  only the active server is listed

## MCP-6: MCP calls fail safely

As an **editor chatting with an agent**,
I want a broken or slow outside server to never break my chat or reach inside the network,
so that I always get an answer and the site stays safe.

Out of scope: sampling and elicitation (never offered).

**Happy path**

AC1 — Expired token refreshes
  Given a personal sign-in whose access token has expired and a valid refresh token
  When  a tool is called
  Then  the call succeeds with a new access token

AC2 — One 401 gets one retry
  Given a server that answers 401 once, then 200
  When  a tool is called
  Then  the call succeeds on the retry

AC3 — One refresh at a time
  Given two web servers refreshing the same sign-in at the same moment
  When  both try to take the refresh lease
  Then  only one refresh request is sent to the service

AC4 — Read retry
  Given a server that times out once, then answers
  When  a read tool is called
  Then  the call succeeds on its second attempt

AC5 — Long results are cut
  Given a tool result of 80,000 characters
  When  it goes back to the model
  Then  it is 50,000 characters ending with "[Result cut at 50,000 characters]"

AC6 — Images are dropped
  Given a result with text and an image
  When  it goes back to the model
  Then  the image is replaced with "[image omitted]"

**Sad path**

AC7 — Down server doesn't fail the turn
  Given an agent with two servers, one of them down
  When  a user chats with the agent
  Then  the turn completes using the working server's tools

AC8 — Failing call returns a message
  Given a server that errors during a call
  When  the model calls one of its tools
  Then  the model gets "Source unavailable: <server name>"

AC9 — Second 401 asks for reconnecting
  Given a server that answers 401 after a refresh
  When  a tool is called
  Then  the sign-in is marked `NeedsReconnecting`

AC10 — invalid_grant asks for reconnecting
  Given a refresh that fails with `invalid_grant`
  When  a tool is called
  Then  the sign-in is marked `NeedsReconnecting`

AC11 — Internal addresses refused
  Given `AllowPrivateAddresses` off and a server whose host resolves to `10.0.4.12`, or that redirects to `169.254.169.254`
  When  any request is made to it
  Then  the connection is refused

## MCP-7: See every MCP call

As an **admin**,
I want a record of every MCP call, without the data it returned,
so that I can see who fetched what from where, and find problems.

Out of scope: filters and paging on the Activity view.

**Happy path**

AC1 — A call is recorded
  Given a run that calls `hubspot_search_contacts`
  When  the call finishes
  Then  a call row holds the user, server, tool, start, finish and outcome Success

AC2 — Activity view
  Given 150 recorded calls for a server
  When  the admin opens its Activity view
  Then  the newest 100 are listed

AC3 — Old calls are removed
  Given a call row 31 days old
  When  the daily cleanup runs
  Then  the row is deleted

**Sad path**

AC4 — Cancelled calls are recorded
  Given a call in flight
  When  the user cancels the turn
  Then  the call row is completed with outcome Cancelled

AC5 — No arguments or results stored
  Given a recorded call
  When  the call row is read
  Then  it holds no arguments and no result text

AC6 — Results stay out of snapshots
  Given audit logging with request snapshots on
  When  a run uses an MCP tool
  Then  the snapshot holds `[MCP result from <server>: not stored]` in place of the result

## MCP-8: Connect my own account from chat

As an **editor**,
I want to connect my own account when the agent needs it, right in the chat,
so that the agent sees only what my account can see, and I don't have to go looking for a
settings page first.

Out of scope: picking servers per chat (later phase).

**Happy path**

AC1 — Stand-in tool for an unconnected server
  Given an agent listing a per-user server the user hasn't connected
  When  the user chats with the agent
  Then  the model is offered `connect_<alias>` instead of the server's tools

AC2 — Card only when needed
  Given that run
  When  the model calls `connect_hubspot`
  Then  the chat shows the "Connect HubSpot CRM to answer this" card

AC3 — The model carries on
  Given the model called `connect_hubspot`
  When  the tool result goes back to the model
  Then  it reads "Not connected: the user has been asked to connect"

AC4 — Connect from the card
  Given the card is showing
  When  the user clicks Connect and finishes sign-in in the popup
  Then  the card shows "Connected. Use retry on the reply to try again."

AC5 — Retry uses the new sign-in
  Given the user just connected
  When  they use the reply's existing retry
  Then  the new run is offered the server's tools

**Sad path**

AC6 — Popup blocked
  Given the browser blocks the sign-in popup
  When  the user clicks Connect
  Then  the card says "Your browser blocked the sign-in window" with a link that opens it in a tab

## MCP-9: Manage my connections

As an **editor**,
I want one place to see, connect, pause and disconnect my own accounts,
so that I control which of my services Umbraco can read.

Out of scope: shared servers (admins manage those).

**Happy path**

AC1 — List my servers
  Given two per-user servers my groups allow, one connected
  When  I open My connections
  Then  both are listed with their status

AC2 — Pause a server
  Given a connected per-user server
  When  I turn "Use in chats" off
  Then  my runs get neither its tools nor its stand-in tool

AC3 — Pause keeps the sign-in
  Given a paused per-user server
  When  I turn "Use in chats" back on
  Then  my runs get its tools without signing in again

AC4 — Disconnect
  Given a connected per-user server
  When  I click Disconnect
  Then  only my sign-in is removed

**Sad path**

AC5 — Can't pause without a sign-in
  Given a per-user server I haven't connected
  When  I call `PUT /my-connections/{serverId}/paused`
  Then  the API answers 404

AC6 — Removed users lose sign-ins
  Given a user with two personal sign-ins
  When  the user is deleted or disabled
  Then  both sign-ins are removed

## MCP-10: See where outside data came from

As an **editor**,
I want to see which outside service each answer used, and be warned before I share it,
so that I don't pass on someone's CRM data by accident.

Out of scope: blocking shares (the sharing policy is a later phase).

**Happy path**

AC1 — Source label on tool chips
  Given a run that called `hubspot_search_contacts`
  When  the chat shows the tool chip, live or after reopening a Workspace chat
  Then  the chip carries the label "HubSpot CRM", even if the server was renamed later

AC2 — Share warning
  Given a Workspace conversation with an MCP result fetched by Anna from HubSpot CRM
  When  a user opens the share picker
  Then  the warning lists "HubSpot CRM, fetched by Anna"
