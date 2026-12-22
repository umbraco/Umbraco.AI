# Plan: Copilot as MCP client (phase 1)

**29 tasks in 6 areas.** Built on `v18/dev` first, then ported to `v17/dev` and `v19/dev`.
Paths are relative to `Umbraco.AI.Agent/src/` unless they say otherwise.

> [!IMPORTANT]
> **2 things gate the build.**
>
> 1. **T2 needs the new dependency approved** (FEASIBILITY question 3):
>    `ModelContextProtocol.Core` 2.4.0, which raises `Microsoft.Extensions.AI.Abstractions` to
>    10.11.0 and other `Microsoft.Extensions.*` packages to 10.0.14 on every line.\
>    *Until then:* T3 to T7 can still be built; T8 onwards waits.
> 2. **The PRs can't merge before the legal/DPA review** (FEASIBILITY question 4).\
>    *Until then:* the v18 PR and T29's ports and docs stay draft.

## Setup

- [ ] **T1** - story: all (every criterion in STORIES.md). Write the pending specs with
  `bdd-specs`: C# specs in `Umbraco.AI.Agent/tests/Umbraco.AI.Agent.Tests.Unit` and
  `Umbraco.AI.Agent.Tests.Integration`, Lit specs beside the new elements in the Agent,
  Agent.UI and Copilot.Workspace clients. Each spec is pending (`[Ignore("Pending")]` /
  `it.skip`). Written here, in the build worktree, because the plan lives on the docs branch.
  Acceptance: `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx` and `npm test` pass, with
  the new specs reported as skipped.
  depends-on: none

- [ ] **T2** - story: MCP-5 (AC3). Add `ModelContextProtocol.Core` 2.4.0 to the root
  `Directory.Packages.props` and reference it from `Umbraco.AI.Agent.Core`; raise the
  `Microsoft.Extensions.AI.Abstractions` floor to 10.11.0 and the other `Microsoft.Extensions.*`
  floors to 10.0.14, following `umbraco-dependencies`. No other dependency changes.
  Acceptance: `dotnet build Umbraco.AI.local.slnx` succeeds; `dotnet list package` shows the
  new floors.
  depends-on: none (gated by FEASIBILITY question 3)

## Agent Core

- [ ] **T3** - story: MCP-1 (AC3, AC4). Add the domain types in `Umbraco.AI.Agent.Core/Mcp/`:
  `AIMcpServer`, `AIMcpServerTool`, `AIMcpSignIn` (with `IsPaused`), `AIMcpPendingSignIn`,
  `AIMcpCall`, the `AIMcpServerSaving/Saved/Deleting/DeletedNotification`s and `AIMcpOptions`
  bound to `Umbraco:AI:Agent:Mcp` (SPEC "Settings"). Add `McpServerAliases` to
  `AIStandardAgentConfig`. Internal by default; public only where an extension point needs it.
  Acceptance: the type specs from T1 for defaults and options binding go green.
  depends-on: T1. parallel-group: A

- [ ] **T4** - story: MCP-1 (AC8), MCP-6 (AC3). Persistence for the four tables in
  ARCHITECTURE "Data model": entities, `UmbracoAIAgentDbContext` DbSets, internal
  `EFCoreAIMcpServerRepository`, `EFCoreAIMcpSignInRepository` (with `TryTakeRefreshLease` as
  one conditional `UPDATE`), `EFCoreAIMcpCallRepository`. One migration per provider,
  `UmbracoAIAgent_AddMcpClient`, with the filtered unique index on `(ServerId, UserKey)`
  (`[UserKey] IS NULL` / `UserKey IS NULL`). Follows `ef-core-data`. Record the migration ID
  in DECISION-LOG.md: the ports reuse it.
  Acceptance: repository integration specs pass on SQLite and SQL Server; the lease spec shows
  only one of two concurrent callers gets the lease.
  depends-on: T3

- [ ] **T5** - story: MCP-2 (AC1, AC2, AC3, AC5, AC7). Add `Uai.McpServer.Manage` to
  `Security/AIAgentPermissions.cs`, the `ManageMcpServersAI` policy in
  `AIAgentAuthorizationPolicies`, a `GrantAIMcpServerPermissions` step in
  `UmbracoAIAgentMigrationPlan` (mirrors `GrantAIAgentPermissions`), and the server user group
  check through `AIPermissionService` (empty = everyone; deleted group matches no one).
  Acceptance: upgrade spec shows a group with the AI section gains the right; permission specs
  for AC2, AC3 and AC7 go green.
  depends-on: T3. parallel-group: A

- [ ] **T6** - story: MCP-1 (AC3-AC6, AC8-AC13), MCP-4 (AC8). `IAIMcpServerService` /
  `AIMcpServerService`: create, update, delete, get, list. Validates R1, R2 (unique,
  format, `connect` reserved) and R9 collisions; protects `ClientSecret` and `StaticToken`
  with `IAISensitiveFieldProtector` (R3); on a URL change marks sign-ins `NeedsReconnecting`
  and clears the client (R4); delete removes sign-ins and pending sign-ins in one scope;
  publishes the notifications.
  Acceptance: service specs for every listed criterion go green.
  depends-on: T4, T5

- [ ] **T7** - story: MCP-6 (AC11), MCP-1 (AC9). `AIMcpOutboundAddressGuard`: a
  `SocketsHttpHandler.ConnectCallback` that resolves the host and refuses private, loopback,
  link-local and metadata addresses on every connection, unless `AllowPrivateAddresses`. One
  named `HttpClient` for all MCP traffic uses it. The server service's save check (R1, R14)
  uses the same address rules.
  Acceptance: specs for a host resolving to `10.0.4.12` and a redirect to `169.254.169.254`
  go green; with the setting on, both connect.
  depends-on: T3. parallel-group: A

- [ ] **T8** - story: MCP-3 (AC1-AC3, AC6-AC12). `IAIMcpSignInService` / `AIMcpSignInService`,
  from the POC's flow: RFC 9728 then RFC 8414 discovery, RFC 7591 registration, PKCE S256, the
  RFC 8707 `resource` parameter, the pending row (10 minutes, consumed once by conditional
  update), callback completion for the matching user and server only (R20), `invalid_client`
  clears the client (R21), static token sign-in. Shared connect needs the Manage right.
  Acceptance: sign-in specs go green against a fake authorization server.
  depends-on: T2, T6, T7

- [ ] **T9** - story: MCP-6 (AC1-AC3, AC9, AC10). `AIMcpBearerTokenHandler`: adds the stored
  token; refreshes an expired token under the lease (others wait up to 10 s and re-read);
  on a 401 refreshes once and retries once; a second 401 or `invalid_grant` marks the sign-in
  `NeedsReconnecting`.
  Acceptance: handler specs go green, including two concurrent refreshes sending one request.
  depends-on: T8

- [ ] **T10** - story: MCP-4 (AC1-AC7, AC10), MCP-5 (AC4). Tool list refresh in the server
  service: reads the live list with the MCP client, stores approved description hashes, flags
  new tools (unticked, access not set), changed descriptions (`ToolListChangedAt`) and
  free-text inputs; approving new text. `AIMcpSchemaSimplifier` per R10.
  Acceptance: refresh and simplifier specs go green; a failed refresh leaves the allowlist
  unchanged.
  depends-on: T9

- [ ] **T11** - story: MCP-5 (AC3), MCP-6 (AC4-AC8), MCP-1 (AC7). `AIMcpFunction :
  DelegatingAIFunction` around `McpClientTool`: `<alias>_<tool>` name cut to 64, simplified
  schema, 30 s timeout, one read retry after 1 s (timeout, connection error, 5xx; never 4xx),
  50,000-character cap, images replaced, Active check per call (one primary-key read), "Source
  unavailable: <server name>" on failure, source tag for T19.
  Acceptance: wrapper specs go green.
  depends-on: T10

- [ ] **T12** - story: MCP-5 (AC2, AC5, AC6, AC9, AC10), MCP-2 (AC2, AC3, AC7), MCP-8 (AC1,
  AC3), MCP-9 (AC2, AC3). `IAIMcpToolSource` / `AIMcpToolSource` and `AIMcpConnectFunction`:
  applies R11 and R12 for the run's acting user, skips paused sign-ins, adds `connect_<alias>`
  for an unconnected, unpaused per-user server, caches the client and tool list per user per
  server for 5 minutes. Called from `AIAgentFactory.CreateStandardAgentAsync` before frontend
  tools.
  Acceptance: tool source specs go green, including an Automate-style run with no acting user.
  depends-on: T5, T11

- [ ] **T13** - story: MCP-7 (AC1, AC3-AC6), MCP-9 (AC6). `AIMcpCallRecorder` on
  `AIToolExecuting`/`AIToolExecuted` (start row, completion incl. Cancelled, no arguments or
  results); snapshot redaction `[MCP result from <server>: not stored]`;
  `AIMcpCallCleanupJob` (daily, `CallRetentionDays`), `AIMcpPendingSignInCleanupJob` (every
  15 min), `AIMcpUserCleanupHandler` (user deleted or disabled). Jobs on
  `RecurringBackgroundJobBase`, running once across web servers.
  Acceptance: recorder, cleanup and redaction specs go green.
  depends-on: T4, T11. parallel-group: B

- [ ] **T14** - **wire: MCP services into the Agent startup composer.** story: MCP-5 (AC2,
  AC5). Register the services, options, named `HttpClient`, notification handlers and jobs in
  `Umbraco.AI.Agent.Startup`.
  Acceptance: the demo site starts; with the POC's sample server added through the service, a
  Copilot chat with an agent listing it calls a tool and gets a result back.
  depends-on: T6, T8, T9, T10, T11, T12, T13

## Management API

- [ ] **T15** - story: MCP-1 (AC1, AC3-AC6, AC9-AC13), MCP-2 (AC4, AC5), MCP-4 (AC1, AC5,
  AC8-AC10), MCP-7 (AC2). Controllers and models under `Umbraco.AI.Agent.Web/Api/Management/Mcp/`
  for `GET /`, `GET /{idOrAlias}`, `POST /`, `PUT`, `DELETE`, `POST /tools/refresh` and
  `GET /calls`, as SPEC "Endpoints". Writes use `ManageMcpServersAI`; reads stay open to AI
  section users. No model carries a secret back.
  Acceptance: Management API specs through the test server go green; `GET /mcp-servers` on
  the demo site answers 200.
  depends-on: T14. parallel-group: C

- [ ] **T16** - story: MCP-3 (AC1, AC3-AC5, AC8-AC10, AC12), MCP-9 (AC1, AC4, AC5).
  `POST /connect`, `GET` and `DELETE /sign-ins`, `GET /my-connections`,
  `PUT /my-connections/{serverId}/paused`, `DELETE /my-connections/{serverId}`, and the
  anonymous `AIMcpSignInCallbackController` (`GET /umbraco/ai/mcp/callback`): an HTML page that
  posts `uai-mcp-connected` to the backoffice origin and never shows tokens or state.
  Acceptance: endpoint specs go green; a real sign-in against the sample server completes on
  the demo site.
  depends-on: T14. parallel-group: C

- [ ] **T17** - story: MCP-5 (AC1, AC8). Agent endpoints carry `mcpServerAliases` on the
  standard config. Agent Deploy carries them inside the config JSON; add a Deploy round-trip
  spec in `Umbraco.AI.Agent.Deploy` (no connector change, per ARCHITECTURE "Not touched").
  Acceptance: saving an agent with aliases through the API returns them; the Deploy spec
  goes green.
  depends-on: T14. parallel-group: C

- [ ] **T18** - **wire: regenerate the Agent OpenAPI client.** story: MCP-1 (AC1). Run
  `npm run generate-client` against the demo site.
  Acceptance: the generated client has the MCP server, sign-in and my-connections calls, and
  `npm run build:agent` passes.
  depends-on: T15, T16, T17

- [ ] **T19** - story: MCP-10 (AC1), MCP-8 (AC2). AG-UI stream mapping in Agent Core: an
  AG-UI `CUSTOM` event `mcp_tool_source` before each MCP tool's result, and
  `mcp_sign_in_required` (server ID and name) when `connect_<alias>` is called. The label is
  saved with the Workspace message, so a renamed or deleted server keeps it.
  Acceptance: stream specs show both events in order; a reopened Workspace chat returns the
  label.
  depends-on: T12. parallel-group: C

## Backoffice: Agent package

- [ ] **T20** - story: MCP-1 (AC1, AC2), MCP-2 (AC6). `mcp-server/` repository, collection,
  Add-ons menu item (same right condition as other AI areas) and delete entity action,
  mirroring `agent/collection`. Localization keys in the Agent `lang` files.
  Acceptance: matches `mockups/mcp-servers-collection.png` on the demo site; hidden for a user
  without the right.
  depends-on: T18

- [ ] **T21** - story: MCP-1 (AC3, AC5-AC7, AC9-AC13), MCP-2 (AC2). Server workspace and
  Details view: header with `uai-status-selector` and the alias `uui-input-lock`, Server,
  Sign-in and Access boxes (`uai-user-group-access-input`), validation messages, the URL-change
  and delete confirm dialogs. Mirrors the agent workspace.
  Acceptance: matches `mockups/mcp-server-details.png`; saving Inactive stops a running chat's
  next call.
  depends-on: T20

- [ ] **T22** - story: MCP-3 (AC4, AC5), MCP-8 (AC6). `mcp-connect-button.element.ts` (popup,
  `postMessage` from the backoffice origin only, 2-second status poll, popup-blocked link) and
  the Connections view (shared box or per-user table).
  Acceptance: matches `mockups/mcp-server-connections.png`; a shared sign-in against the
  sample server finishes from the button.
  depends-on: T21. parallel-group: D

- [ ] **T23** - story: MCP-4 (AC1-AC5, AC7-AC10). Tools view: allow checkboxes, access tags,
  New / Changed / Sends free text tags, "Approve new text", Refresh, the not-connected and
  error states.
  Acceptance: matches `mockups/mcp-server-tools.png`.
  depends-on: T21. parallel-group: D

- [ ] **T24** - story: MCP-7 (AC2). Activity view: the last 100 calls, no arguments or
  results, "No calls yet" when empty.
  Acceptance: matches `mockups/mcp-server-activity.png`.
  depends-on: T21. parallel-group: D

- [ ] **T25** - story: MCP-5 (AC1, AC7, AC11). Agent Governance view gets the "MCP servers"
  box with `mcp-server-picker.element.ts` (active servers only; a missing alias shows "Not
  found on this site").
  Acceptance: matches `mockups/agent-mcp-servers.png`; saved aliases round-trip.
  depends-on: T18. parallel-group: D

- [ ] **T26** - story: MCP-9 (AC1-AC5). My connections as a `userProfileApp`: per-user
  servers the user's groups allow, Connect / Reconnect / Disconnect, "Use in chats" switch.
  Check the popup on v17 here (SPEC guess 5); if it fails, log it and connect from the chat
  card only.
  Acceptance: matches `mockups/my-connections.png`; pausing removes the server from the
  user's next run.
  depends-on: T22

## Chat and Workspace

- [ ] **T27** - story: MCP-8 (AC2, AC4, AC5), MCP-10 (AC1). Agent.UI chat library:
  `run.controller.ts` handles `mcp_tool_source` and `mcp_sign_in_required`;
  `tool-status.element.ts` shows the source label; `mcp-connect-card.element.ts` reuses the
  connect button and ends at "Connected. Use retry on the reply to try again."
  Acceptance: matches `mockups/chat-mcp.png` in the Copilot sidebar and Workspace; retry
  after connecting gets the server's tools.
  depends-on: T19, T22

- [ ] **T28** - story: MCP-10 (AC2). Copilot Workspace share picker: the server adds
  `externalSources` from saved labels; the warning lists each source with who fetched it,
  beside the attachments warning.
  Acceptance: matches `mockups/share-warning.png`.
  depends-on: T19. parallel-group: E

## Shipping

- [ ] **T29** - story: all. Ports and docs: port the merged v18 work to `v17/dev` and
  `v19/dev` with `change-backport` (same migration IDs as T4), and write the docs for 17, 18
  and 19 with `umbraco-docs-pr`. Each port and the docs PR stay draft until the legal/DPA
  review is done.
  Acceptance: both ports build and pass their tests; a smoke test against the sample server
  passes on each line's demo site.
  depends-on: T26, T27, T28
