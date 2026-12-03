# Fix denied tool calls breaking Anthropic chats, and parallel approvals

Branch `v18/topic/fix-stored-string-tool-results`, cut from `v18/dev`. Source: tracker issue #810.

## Problem

In Copilot Workspace, a chat with an Anthropic thinking model can fail with "The request was
rejected by the AI service" after a tool call is denied. When the agent asks for several
approvals at once (for example four parallel publishes), only the first card is shown. The
others are silently denied with a wrong "browser was reloaded" reason, which also triggers the
first bug.

## Repro

1. Copilot Workspace on the v18 demo site, Anthropic thinking profile (`anthropic-demo`).
2. Ask the agent to publish four pages in parallel. Approve.
3. Expected: four approval cards, one after another, each answered, then one resume.
   Actual: one card; three calls auto-denied as "browser was reloaded".
4. Continue the chat. With Anthropic's binding check forced (beta
   `thinking-binding-controls-2026-08-01`, `thinking.block_binding.prefix_mismatch_behavior:
   "error"`), the next request returns 400 `Invalid signature in redacted_thinking block`.
   Unquoting the stored rejection text in the captured request makes it 200.

## Cause

- `Umbraco.AI.Agent.Copilot.Workspace/src/Umbraco.AI.Agent.Conversations.Core/Conversations/AIStoredMessageMapper.cs:25`:
  `TryDeserialize` turns a `FunctionResultContent.Result` that was a `string` into a
  `JsonElement` of kind `String`. The Anthropic adapter then sends it JSON-quoted, so the
  history no longer matches what the model signed. Hits every string tool result: a user Deny
  (M.E.AI rejection text), the auto-deny in `AIApprovalDenialHelper`, and
  "The user cancelled this tool call." from `AGUIStreamingService.ExtractToolResultsFromResume`.
  All stored reads go through this mapper (`ConversationChatHistoryProvider`,
  `AIResentTurnMerger`, `AIRepeatedTurnRepairer`), so one fix covers them.
- `Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/transport/uai-agent-client.ts:308-311`:
  `#handleRunFinished` surfaces only `interrupts[0]`. The server emits one `human_approval`
  interrupt per call, and `AIAgentService.ResolveStaleApprovalRequestsAsync` auto-denies every
  call the resume doesn't cover.

## Approach

Backend: after deserializing a stored message, map any `FunctionResultContent.Result` that is a
`JsonElement` of kind `String` back to a plain `string`, in the one mapper every read goes
through. Object results stay `JsonElement`, as they are today. Frontend (option A, chosen by the
user): the client surfaces every interrupt (new `interrupts` array on the run-finished event; the
old `interrupt` field stays as the first one, so nothing breaks). The run controller queues
`human_approval` interrupts and shows the existing approval card for each in turn, collecting
the answers, then sends one resume with every entry. The server already handles a resume with
many entries. Cancelling the turn clears the queue, as it clears the single card today.

## Tasks

- [ ] Keep string tool results as strings when a stored message is read back
  (`AIStoredMessageMapper`), with unit tests: a string result round-trips as `string` and
  serializes byte-identical before and after; an object result stays a `JsonElement`.
- [ ] Surface every interrupt from `UaiAgentClient` (`interrupts` array, `interrupt` kept as the
  first) and, in `UaiRunController`/`UaiHitlContext`, show `human_approval` interrupts one card
  at a time and resume once with all answers (Copilot and Copilot Workspace chat, inline
  approval card). Vitest coverage for the queue: N interrupts produce N cards in order and one
  resume with N entries; a denial marks only that call as errored; cancel clears the queue.

## Out of scope

- A batch "Approve all / Deny all" card.
- The reporter's later points on #810 (Anthropic system prompt order, wrong culture for
  blocks). Separate issues.
- Porting to v17 and v19 (asked after the PR).

## Decisions

- 01-12-2026: One approval card at a time, then a single resume with every answer (user).
- 01-12-2026: Batch mode only when every interrupt is `human_approval`; a mix with `tool_call`
  keeps the old first-only flow (change-build, task 2, agent).
- 01-12-2026: A string result that was a `JsonElement` before saving (M.E.AI
  `AIFunctionFactory.Create`, an AG-UI resume payload) now reads back as plain text. No in-repo
  path stores one; noted in the mapper's doc comment (change-build, task 1, agent).

## Follow-ups

- `ConcurrentSessionStateLoad_And_PrepareAgentExecution_ReproducesAmbientScopeRace` is flaky on
  clean `v18/dev` (2 of 4 runs failed).
- Port to v17 and v19.

## Log

PR: https://github.com/umbraco/Umbraco.AI/pull/818


- Task 1: unit tests 2/5 failed before, 221/221 Workspace unit pass after. Review PASS.
- Task 2: 11 new Vitest tests; agent 20, agent-ui 25, copilot 43, copilot-workspace 102 pass;
  all frontend builds pass. Review PASS.
- Live (v18 demo, Anthropic Sonnet 5.5 through a logging proxy): 4 parallel publishes gave 4
  cards in turn, one resume with 4 results (3 run, 1 denied), no "reloaded" text. After reload,
  the denial is plain text on the wire and the follow-up passes the forced binding check (200).
  The quoted form did not give a 400 in this run (no thinking block in the denied call's turn).
