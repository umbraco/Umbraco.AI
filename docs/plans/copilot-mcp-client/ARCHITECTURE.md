# Architecture: Copilot as MCP client (phase 1)

Admins add remote MCP servers in the Agent package. Each sign-in is stored encrypted in our own
tables, and a tool source inside `AIAgentFactory` adds the allowed read tools of the signed-in
servers to every agent run, through a token handler we own.

![How a run gets MCP tools](./diagrams/run-tool-source.svg)

> [!IMPORTANT]
> **4 guesses need your OK.**
>
> 1. **Call details go in a fourth table** (`umbracoAIAgentMcpCall`), next to the three agreed
>    tables, and are kept 30 days. The CMS audit can't hold a row that is written at the start
>    and completed later.\
>    *If not:* calls go to the CMS audit as two entries (started, finished), with no duration
>    column and no screen of their own.
> 2. **Source labels travel as an AG-UI `CUSTOM` event** (`mcp_tool_source`), sent just before
>    the tool's result. `TOOL_CALL_RESULT` stays to the AG-UI spec.\
>    *If not:* we add a field to our `ToolCallResultEvent`, which other AG-UI clients ignore.
> 3. **We use `ModelContextProtocol.Core`,** the client-only package, not `ModelContextProtocol`
>    (which adds hosting). The POC used it. Same dependency floors.\
>    *If not:* the full package, with more transitive packages on every site.
> 4. **Server rows are read once per call,** not cached, so saving a server as Inactive stops calls already in
>    a running chat. One primary-key read per tool call.\
>    *If not:* a cache with a cache refresher, and Inactive takes effect at the next run.

## Decisions

- **Everything lives in `Umbraco.AI.Agent`,** not Workspace or Core, so the sidebar, Workspace
  and Automate share it. No Core change, so the Core minimum stays where it is.
- **We run the OAuth sign-in ourselves; the MCP library never signs in.** A `DelegatingHandler`
  we own adds the stored token to each request. Proven in the POC: the library's own flow keeps
  its secrets in memory and can't finish on another server or after a restart.
- **Three tables for servers and sign-ins** (agreed 22-12-2026): servers, sign-ins (one row
  per server per user, no user = shared), pending sign-ins. Allowed tools are JSON on the
  server row, not their own table.
- **The refresh lock is a conditional update on the sign-in row** (`RefreshLeaseUntil`), the
  same way collaborative chats lock a run. It holds across web servers. Rejected: a CMS lock
  row (packages can't add `umbracoLock` IDs safely across versions) and an in-process lock
  (POC only; fails with two web servers).
- **One rejected token gets one refresh and one retry.** A 401 from the MCP server triggers a
  refresh under the lease, then a single retry. Found in the POC.
- **A forgotten client registration re-registers.** An `invalid_client` from the service clears
  the stored client and registers again on the next sign-in. Found in the POC.
- **The tool source runs inside `AIAgentFactory.CreateStandardAgentAsync`,** so every route
  that builds an agent gets the tools, orchestrated sub-agents included. Rejected: filling
  `additionalTools` from the AG-UI controller (Automate and inline runs would get nothing).
- **Phase 1 adds read tools only.** A tool flagged Write, or not flagged, is never added. So
  the approval wrap, the sidebar's destructive lock and `AllowMultipleToolCalls` don't need to
  know about MCP tools yet.
- **Each MCP tool is our own wrapper,** `AIMcpFunction : DelegatingAIFunction`, around the
  library's `McpClientTool`. The wrapper owns the name prefix, the simplified schema, the
  timeout, the read-only retry, the result cap, the Active check and the source tag.
- **Agents refer to servers by alias,** in a new `McpServerAliases` list on
  `AIStandardAgentConfig`. Aliases survive Deploy; IDs don't match across environments.
![Who gets a server's tools](./diagrams/permissions-flow.svg)

- **Permissions follow the AI permissions model** (`.claude/memory/ai-permissions-model.md`):
  a new area right `Uai.McpServer.Manage` with policy `ManageMcpServersAI`, granted on upgrade
  to groups with the AI section; and a "who can use it" user group list on the server, using
  Core's `uai-user-group-access-input` and checked in `AIPermissionService`, the same as
  agents and prompts. Rejected: reusing the Manage agents right (every AI area has its own);
  requiring at least one group (agents treat empty as everyone); per-group server denies on
  the agent (the agent's and server's group lists already cover who gets what).
- **The server list sits under the AI section's Add-ons menu,** next to Agents, because the
  Agent package owns it. Rejected for now: Configuration, next to Connections.
- **An unconnected per-user server gives the model one stand-in tool,** `connect_<alias>`
  (`AIMcpConnectFunction`), described as "Call this when you need <server name>. The user
  hasn't connected it yet." Calling it returns "Not connected: the user has been asked to
  connect" to the model and sends an AG-UI `CUSTOM` event `mcp_sign_in_required` with the
  server's ID and name, which shows the connect card. So the card shows only when a question
  needs that server. Once connected, the user reruns with the message's existing retry. Rejected: a card before every run (shows when not needed) and blocking
  the run until the user connects (blocks questions that don't need the server).
- **Servers aren't tool scopes.** Scopes are a Core collection built at startup. A server picker
  in the Agent package, resolved there.
- **Calls run as the sender.** Collaborative conversations makes the sender the request's
  user, so nothing else is needed.
- **Personal sign-ins are used only when the run carries an acting user,** which only the chat
  routes (Copilot sidebar and Workspace) set. A run with no acting user (Automate, scheduled,
  inline, programmatic) gets shared servers only, even if a backoffice user is signed in on
  that request. Rejected: reading the current backoffice user (an Automate run started by a
  save would fetch with the saver's account); tying Automate to its service principal (it
  can't sign in, so someone would have to sign in for it in the backoffice).
- **Outbound requests go through one guarded `HttpClient`.** A `SocketsHttpHandler.ConnectCallback`
  resolves the host and refuses private, loopback, link-local and metadata addresses on every
  connection, so redirects and published discovery addresses are checked too.
- **The client declares no sampling and no elicitation.** No handlers are registered, so the
  library never advertises them.
- **The sign-in popup reports back with `postMessage`,** to the backoffice origin only, and the
  opener also polls the server's status every 2 seconds in case the popup lost its opener.

## What changes

**Server: Agent Core** (`Umbraco.AI.Agent/src/Umbraco.AI.Agent.Core/`)

```text
Mcp/
├── AIMcpServer.cs                      # server: alias, URL, auth type, mode, tools, groups, active
├── AIMcpServerTool.cs                  # one allowed tool: name, access (read/write/unset), approved description hash
├── AIMcpSignIn.cs                      # sign-in: server, user (null = shared), tokens, URL, issuer, lease
├── AIMcpPendingSignIn.cs               # state, PKCE verifier, user, server, redirect, expiry
├── AIMcpCall.cs                        # call record: who, server, tool, started, finished, outcome
├── IAIMcpServerService.cs              # CRUD, refresh tool list
├── AIMcpServerService.cs
├── IAIMcpSignInService.cs              # start, complete, disconnect, list, get token
├── AIMcpSignInService.cs               # discovery, registration, PKCE, refresh lease (from POC)
├── IAIMcpToolSource.cs                 # tools for one run: agent, acting user, runtime context
├── AIMcpToolSource.cs                  # access checks, one client per user per server
├── AIMcpFunction.cs                    # wrapper: prefix, schema, timeout, retry, cap, source tag
├── AIMcpConnectFunction.cs             # stand-in tool for an unconnected per-user server
├── AIMcpSchemaSimplifier.cs            # makes schemas every provider accepts
├── AIMcpBearerTokenHandler.cs          # adds token, refresh-and-retry on 401
├── AIMcpOutboundAddressGuard.cs        # ConnectCallback that refuses internal addresses
├── AIMcpCallRecorder.cs                # AIToolExecuting/Executed handlers write AIMcpCall rows
├── AIMcpPendingSignInCleanupJob.cs     # RecurringBackgroundJobBase, every 15 min
├── AIMcpCallCleanupJob.cs              # RecurringBackgroundJobBase, daily, 30 days
├── AIMcpUserCleanupHandler.cs          # user deleted or disabled: remove their sign-ins
├── AIMcpServerSaving/Saved/Deleting/DeletedNotification.cs
└── AIMcpOptions.cs                     # Umbraco:AI:Agent:Mcp settings
Agents/
├── AIStandardAgentConfig.cs            # adds McpServerAliases
Chat/
└── AIAgentFactory.cs                   # calls IAIMcpToolSource before frontend tools
AGUI/
└── (stream mapping)                    # sends mcp_tool_source before an MCP tool's result
```

**Server: persistence** (`Umbraco.AI.Agent.Persistence*`)

```text
Mcp/
├── AIMcpServerEntity.cs, AIMcpSignInEntity.cs, AIMcpPendingSignInEntity.cs, AIMcpCallEntity.cs
├── EFCoreAIMcpServerRepository.cs      # internal
├── EFCoreAIMcpSignInRepository.cs      # internal; TryTakeRefreshLease is one conditional UPDATE
└── EFCoreAIMcpCallRepository.cs        # internal
UmbracoAIAgentDbContext.cs              # four new DbSets
Persistence.SqlServer/Migrations/UmbracoAIAgent_AddMcpClient.cs
Persistence.Sqlite/Migrations/UmbracoAIAgent_AddMcpClient.cs
```

**Server: Management API** (`Umbraco.AI.Agent.Web/Api/Management/Mcp/`)

```text
Controllers/   # servers CRUD, tools refresh, sign-ins, connect, my connections, calls
Models/        # request and response models; no model carries a secret back
Mapping/
Callback/
└── AIMcpSignInCallbackController.cs    # anonymous GET /umbraco/ai/mcp/callback
```

What each route does: [SPEC.md](SPEC.md#endpoints).

**Backoffice: Agent package** (`Umbraco.AI.Agent.Web.StaticAssets/Client/src/`)

```text
mcp-server/
├── collection/                         # list under Add-ons, mirrors agent/collection
├── workspace/mcp-server/views/
│   ├── details-workspace-view.element.ts
│   ├── tools-workspace-view.element.ts
│   ├── connections-workspace-view.element.ts
│   └── activity-workspace-view.element.ts
├── entity-actions/                     # delete
├── menu/                               # Add-ons menu item
├── repository/
└── components/
    ├── mcp-server-picker.element.ts    # used on the agent's governance view
    └── mcp-connect-button.element.ts   # opens the popup, waits for postMessage or status
agent/workspace/agent/views/
└── agent-governance-workspace-view.element.ts   # new "MCP servers" box
user-profile-app/
└── my-connections.element.ts           # userProfileApp extension
```

**Backoffice: chat library** (`Umbraco.AI.Agent.UI`)

```text
chat/services/run.controller.ts         # handles mcp_tool_source and mcp_sign_in_required
chat/components/tool-status.element.ts  # optional source label under the tool name
chat/components/mcp-connect-card.element.ts   # Connect, then "Connected"; rerun uses the existing retry
```

**Copilot Workspace** (`Umbraco.AI.Agent.Copilot.Workspace`)

```text
conversation/modal/share-picker-modal.element.ts  # warning lists outside sources and who fetched
(server) share picker data                         # adds externalSources from saved labels
```

- **Events:** `AIMcpServerSaving`, `Saved`, `Deleting`, `Deleted` notifications. Deleting a
  server removes its sign-ins and pending sign-ins in the same scope.
- **Audit log:** MCP results are left out of the AI request snapshot. The snapshot keeps the
  call and a placeholder `[MCP result from <server>: not stored]`.
- **Usage dashboard:** unchanged. Token use from MCP tool lists already counts as the run's
  input tokens.

Not touched: Deploy for servers (phase 4; agents still deploy and keep their aliases), search
index (not indexed), version history for servers (not versioned in phase 1), Core tool scopes
(servers aren't scopes), the sidebar's destructive lock (no MCP writes in phase 1).

## Data model

![MCP tables](./diagrams/mcp-data-model.svg)

```text
umbracoAIAgentMcpServer
  Id                     Guid         PK
  Alias                  nvarchar(100) unique
  Name                   nvarchar(255)
  Url                    nvarchar(2048)
  AuthType               int          0 None, 1 OAuth, 2 StaticToken
  SignInMode             int          0 Shared, 1 PerUser
  IsActive               bit
  ToolsJson              nvarchar(max)   [{ name, access, approvedDescriptionHash, approvedDescription }]
  ToolListChangedAt      datetime?       set when the live list no longer matches
  AllowedUserGroupIds    nvarchar(max)   JSON array of user group keys
  ClientId               nvarchar(255)?  registered or pasted
  ClientSecret           nvarchar(max)?  encrypted, write-only
  StaticToken            nvarchar(max)?  encrypted, write-only
  RegisteredForUrl       nvarchar(2048)? client was registered for this URL
  DateCreated, DateModified, CreatedByUserId, ModifiedByUserId

umbracoAIAgentMcpSignIn
  Id                     Guid         PK
  ServerId               Guid         FK → Server, cascade delete
  UserKey                Guid?        null = the shared sign-in
  AccountLabel           nvarchar(255)?  "Connected as …", from the token or userinfo
  AccessToken            nvarchar(max)   encrypted
  RefreshToken           nvarchar(max)?  encrypted
  ExpiresAt              datetime?
  Url                    nvarchar(2048)  server URL at sign-in
  Issuer                 nvarchar(2048)?
  Status                 int          0 Connected, 1 NeedsReconnecting
  IsPaused               bit          default 0; the user's own pause (R12a), never on the shared row
  RefreshLeaseUntil      datetime?    conditional-update lock
  ConnectedByUserKey     Guid         who clicked Connect
  DateCreated, DateModified
  unique (ServerId, UserKey)   one shared row per server: filtered unique index where UserKey is null

umbracoAIAgentMcpPendingSignIn
  State                  nvarchar(100) PK   random, 32 bytes base64url
  ServerId               Guid
  UserKey                Guid?        null when starting a shared sign-in
  StartedByUserKey       Guid
  CodeVerifier           nvarchar(max)  encrypted
  RedirectUri            nvarchar(2048)
  ExpiresAt              datetime     10 minutes
  ConsumedAt             datetime?    set by a conditional update; second use fails

umbracoAIAgentMcpCall
  Id                     Guid         PK
  ServerId               Guid         no FK: rows outlive a deleted server
  ServerAlias            nvarchar(100)
  ToolName               nvarchar(255)
  UserKey                Guid?        the acting user; null for background runs
  SignInKind             int          0 Shared, 1 Personal, 2 StaticToken, 3 None
  AgentId                Guid?
  ConversationId         Guid?
  StartedAt              datetime
  FinishedAt             datetime?
  Outcome                int?         0 Success, 1 Error, 2 Timeout, 3 Blocked, 4 Cancelled
  ErrorMessage           nvarchar(1000)?  never the result text
  index (ServerId, StartedAt)
```

- **SQL Server and SQLite:** one migration per provider, with the same name and ID on v17, v18
  and v19. The filtered unique index for the shared row is `HasFilter("[UserKey] IS NULL")` on
  SQL Server and `HasFilter("UserKey IS NULL")` on SQLite.
- **The refresh lease** is `UPDATE … SET RefreshLeaseUntil = @now + 30s WHERE Id = @id AND
  (RefreshLeaseUntil IS NULL OR RefreshLeaseUntil < @now)`. One row changed means you hold it.
  Others wait up to 10 seconds, re-reading the row, and use the new token.
