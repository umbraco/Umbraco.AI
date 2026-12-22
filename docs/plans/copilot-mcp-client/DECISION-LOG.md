# Decision log: Copilot as MCP client

Newest first. The current model lives in [FEASIBILITY.md](FEASIBILITY.md); this file records
when and why each call was made.

## 22-12-2026: Phase 1 plan

- **Pending specs are written as task T1, in the build worktree,** not during planning. The
  plan sits on the docs branch (`v18/topic/copilot-mcp-feasibility`), and `feature-build`
  stops on uncommitted test files outside the plan folder.
- **Built on `v18/dev` first,** then ported to v17 and v19 with `change-backport`, reusing
  the migration ID from T4.
- **The tool source (T12) waits for the wrapper (T11)** so the run never sees an unwrapped
  `McpClientTool` (no prefix, no timeout, no cap).
- **Sign-in (T8) waits for the address guard (T7):** discovery and registration requests go
  out through the guarded client from the first line of code.
- **Backend through T19 before any screen,** so the OpenAPI client is generated once (T18).

## 22-12-2026: Phase 1 design

- **Ships on v17, v18 and v19 together,** like collaborative conversations, which it builds on.
  Rejected: v18 and v19 only; v19 only.
- **The spec lives in this plan folder,** not on the POC branch, which never merges. POC.md was
  copied in.
- **Three Agent tables for servers and sign-ins:** servers (allowed tools as JSON, registered
  client), sign-ins (one row per server per user, no user = shared, refresh lease columns) and
  pending sign-ins. Rejected: a separate tools table (one more table to keep in sync); storing
  servers as a Core Connection type (needs a Core change, and Connections send decrypted
  values to the browser).
- **Refresh lock is a conditional update on the sign-in row,** the same pattern as the
  collaborative run lock. Rejected: CMS lock rows; in-process locks (the POC's, which fails on
  two web servers).
- **Two POC gaps become rules:** refresh and retry once on a 401 (SPEC R16); re-register on
  `invalid_client` (SPEC R21).
- **Tool source runs inside `AIAgentFactory`,** so every route gets MCP tools. Rejected:
  filling `additionalTools` from the chat controllers.
- **Phase 1 adds read tools only,** so approval wrapping and the sidebar lock don't change yet.
- **Automate and other runs with no acting user get shared servers only.** Its service
  principal can't sign in, so someone would have to sign in for it in the backoffice.
- **MCP servers stay under Add-ons,** next to Agents, for now. Rejected: Configuration.
- **The connect card shows only when the model calls a stand-in `connect_<alias>` tool,**
  Once connected, the user reruns with the message's existing retry, not a new button.
  Rejected: a card before every run; blocking the run; a Retry button on the card.
- **MCP permissions match agents and prompts:** own `Uai.McpServer.Manage` right, a server
  user group list where empty means everyone, and no per-group server denies on the agent.
  Rejected: reusing Manage agents, requiring a group, a third deny layer on the agent.
- **The agent's box is "MCP servers": the full set of servers the agent can use.** Nothing
  outside it reaches the agent in phase 1.
- **Users can pause a per-user server for themselves in phase 1,** from My connections, kept
  as `IsPaused` on their sign-in row. Paused servers get no connect card.
- **Later, "Allow personal MCP connections" (agent setting, default off)** lets people add
  servers beyond the agent's list, picked only from servers admins added to the site that
  their groups allow. Rejected: any address a user types (skips admin review, read-only
  tools and the address guard). Replaces the study's "Let users add their own connections".
- **Servers use the Active/Inactive header switch and the alias lock in the header,** as
  agents and prompts do (`uai-status-selector`, `isActive`). Rejected: an Enabled toggle in
  the form, an Alias property row, and a separate "Disable now" action and endpoint (saving
  as Inactive already stops calls at once, since rows are read per call).
- Open guesses are listed at the top of ARCHITECTURE.md and SPEC.md.

## 22-12-2026: Collaboration first, both sign-in types in phase 1

- **Collaborative conversations is built before MCP** (PR #854). MCP needs its server side (T1 to
  T10), so each call can run as the person who sent the message. Answers old question 6.
- **Personal sign-in moves from phase 2 to phase 1,** next to shared sign-in. MCP is needed by
  February 2027. Writes and user-added servers stay in phase 2. This replaces the 11-11 finding
  that phase 1 needs no acting user: in a collaborative chat the sender may not be the owner.
- **Shared sign-ins work in collaborative chats too,** for any sender whose user group is allowed
  the server. They stay read-only. Rejected: blocking them in collaborative chats; dropping them
  for now (Automate has nobody to sign in).
- **The share warning moves from phase 3 to phase 1,** because everyone in a chat sees what any
  member fetched.

## 11-11-2026: Review of the feasibility study

Six single-lens reviewers (hidden assumptions, failure cases, phasing, over-building, security,
internal consistency) raised about 50 findings, grouped into 33 issues. Each was checked by a
skeptic against the code, the MCP C# SDK source (v2.4.0) and the MCP spec. 15 survived, plus a
batch of contradictions. All survivors were accepted and folded into FEASIBILITY.md.

### Decisions taken during triage

- **Run the OAuth login ourselves; the MCP library uses and refreshes the tokens.** The SDK keeps
  the PKCE verifier and state in local variables and does the code exchange privately
  (`ClientOAuthProvider` is internal), so a callback on another server or after a restart can't
  finish. Rejected: keeping the SDK flow and holding the request open while polling the database
  (breaks on restart or a slow login).
- **No write tools on shared-account servers, for now.** Every write would be logged in the
  outside system as the admin who signed in. Writes need personal sign-in. Consequence: Automate
  gets no MCP writes. Rejected: writes with approval; writes only with a confirmed service
  account.
- **Audit keeps call details only.** MCP results are left out of AI request snapshots, which every
  AI section user can read and which are kept 14 days (`AIAuditLogOptions` defaults). Rejected:
  full data for shared servers only; keeping everything as today.

### Accepted findings

- **Refresh race.** Many editors and web servers share one token; concurrent refreshes can make
  the service revoke it. The SDK only locks per client instance. Refresh runs under a database
  lock. Automate's `OAuthCredentialsService` has no lock.
- **Old token sent to a new host.** The SDK attaches a cached token on the first request with no
  check against the current URL. Token rows store URL and issuer; editing the URL forces
  reconnecting.
- **Secrets returned to the browser.** The Connections API returns decrypted settings and only
  masks them on screen. MCP secrets are write-only from day one. (Version snapshots already mask
  them; that part of the finding was wrong.)
- **Dependency floors.** `ModelContextProtocol` 2.4.0 needs `Microsoft.Extensions.AI.Abstractions`
  ≥ 10.11.0 and `Microsoft.Extensions.*` ≥ 10.0.14; part of the dependency sign-off.
- **Servers aren't tool scopes.** Scopes are a startup-time Core collection. Use an Agent-side
  server picker and resolve IDs in the Agent package. Resized S → M.
- **Auto pick can't filter with a selector step.** Selectors return one agent or nothing.
  Filtering moves to candidate selection; Workspace loads servers before picking. Resized S → M.
- **Tool source must cover every route.** Only AG-UI fills `additionalTools`; Automate and inline
  runs pass nothing. Approval policy and `AllowMultipleToolCalls` only cover registered tools.
- **Source labels don't reach the live chat.** The AG-UI tool result event carries only content.
  Needs a stream field. Resized S → M.
- **Read-only not enforced in phase 1.** Per-tool read/write flags move into phase 1; unflagged
  tools are treated as writes.
- **Agents deploy with dangling server references.** Agent Deploy copies scope IDs with no
  dependency. Agents refer to servers by alias; Agent Deploy flags missing servers, from phase 1.
- **Retries and cancel.** Only read tools are retried. Audit rows are written when a call starts.
- **Data leaking out through read tools.** Recorded as a risk; admins see a warning on read tools
  taking free text or URLs.
- **Contradictions.** Verdict, collaboration section, sizes, terms and phase list rewritten to
  match the 11-11 decisions. Open questions moved to one list at the top.

### Rejected findings (one line each)

- Phase 2 needs more migrations than the add-on list covers: they are new nullable columns, no
  data moves.
- Acting user is needed in phase 1: in phase 1 the sender is always the owner.
- Open questions should be phase gates: they are listed as questions already.
- Legal review is tied only to phase 2: it was already a standing open question (now question 4).
- Approvals resumed after settings change: each run rebuilds the tool list, so removed tools
  don't run.
- Renamed tools in old history: same as any tool leaving an agent today; covered by "old
  conversations".
- Admin permission is just AI section access: that is the existing admin boundary for the whole
  AI section.
- SDK doesn't persist client registration: `TokenContainer` stores the client ID and secret since
  2.3.0.
- Over-building (per-server groups duplicate agent overrides, user-added servers, seven layers,
  write design, single-option mode, project level, two connect places): each was an explicit
  decision with no unseen cost shown.

### Handled separately

One finding concerned existing shipped code rather than this plan. It is being handled through
private disclosure and is not described here.

## 11-11-2026: Model decisions

- **One kind of server:** remote MCP over Streamable HTTP. No per-service code.
- **OAuth in phase 1** (shared account); personal sign-in in phase 2.
- **MCP SDK, not Automate's OpenIddict package**, for discovery, registration and token use.
- **User group access per server**, checked on the server.
- **Servers are per agent, not global.** "Always use these servers" plus "Let users add their own
  connections" (default No). Users turn servers on per chat or project.
- **Auto pick respects user servers**, and the chat says when a server can't be used.
- **MCP writes blocked in the sidebar**, pointing to Workspace. Rejected for now: a per-server
  opt-in with approval.
