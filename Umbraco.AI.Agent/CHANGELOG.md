# Changelog - Umbraco.AI.Agent

All notable changes to Umbraco.AI.Agent will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@19.0.1...Umbraco.AI.Agent@19.1.0) (2026-12-21)

### feat

* **agent:** Add agent memory and the personal context switch (#851) ([ec38976](https://github.com/umbraco/Umbraco.AI/commit/ec38976e1d6c55bda5973a61a63d1ac3610a88ef)), closes [#851](https://github.com/umbraco/Umbraco.AI/issues/851)
* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#884) ([ff71f9a](https://github.com/umbraco/Umbraco.AI/commit/ff71f9acf824bf05205465160ccb0814a5d63286)), closes [#884](https://github.com/umbraco/Umbraco.AI/issues/884)

### fix

* **agent:** Grant frontend tools from user group scope allows (#930) ([ef0c8f5](https://github.com/umbraco/Umbraco.AI/commit/ef0c8f5b480549339942b129342ffe5698616c04)), closes [#930](https://github.com/umbraco/Umbraco.AI/issues/930) [#908](https://github.com/umbraco/Umbraco.AI/issues/908) [#916](https://github.com/umbraco/Umbraco.AI/issues/916)
* **core,search,agent,prompt,conversations:** Start SQLite write scopes with a write (#927) ([da65ea5](https://github.com/umbraco/Umbraco.AI/commit/da65ea594b186abe6f5a06e1a0b192d2ddbb4488)), closes [#927](https://github.com/umbraco/Umbraco.AI/issues/927) [#892](https://github.com/umbraco/Umbraco.AI/issues/892) [#901](https://github.com/umbraco/Umbraco.AI/issues/901)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@19.0.0...Umbraco.AI.Agent@19.0.1) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 19.1.0.

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@19.0.0-rc.1...Umbraco.AI.Agent@19.0.0) (2026-12-10)

### ⚠ BREAKING CHANGES

* Knowledge sets are opt-in per agent and prompt: installing a package no longer makes its knowledge sets available to every request. A set reaches an agent or prompt only when assigned to it (or passed as an override). On upgrade, existing standard agents and prompts are given every installed set once.

### feat

* **core,agent,prompt,automate,agent-deploy,prompt-deploy,copilot-workspace:** Granular permissions (#805) ([d7fe168](https://github.com/umbraco/Umbraco.AI/commit/d7fe168530eb367876942d6805113655bdbe0cb1)), closes [#805](https://github.com/umbraco/Umbraco.AI/issues/805) [#779](https://github.com/umbraco/Umbraco.AI/issues/779)
* Make knowledge sets opt-in per agent and prompt (v19) (#848) ([192e4e6](https://github.com/umbraco/Umbraco.AI/commit/192e4e6d11afc6188ded79cb76a6e43869c2636c)), closes [#848](https://github.com/umbraco/Umbraco.AI/issues/848) [#849](https://github.com/umbraco/Umbraco.AI/issues/849)

### fix

* **agent,agent-ui,copilot-workspace:** Keep denied tool results and parallel approvals intact (#820) ([97b98d4](https://github.com/umbraco/Umbraco.AI/commit/97b98d453fc36d104e033b0bdceecaa373b02a09)), closes [#820](https://github.com/umbraco/Umbraco.AI/issues/820) [#818](https://github.com/umbraco/Umbraco.AI/issues/818)
* **agent,automate:** Don't fire AI Agent Run Failed when the user cancels a run ([a2e1d22](https://github.com/umbraco/Umbraco.AI/commit/a2e1d2275a7ca414e47457ca89f2d900d6b1777d))
* **agent,automate:** Fill AI Agent Run Completed's response for chat runs (#858) ([0464f88](https://github.com/umbraco/Umbraco.AI/commit/0464f883048bd8e04a85b758514ac3b3e1545e48)), closes [#858](https://github.com/umbraco/Umbraco.AI/issues/858)
* **deps,agent:** Move zod to 4.6.6 or later (#791) ([958f041](https://github.com/umbraco/Umbraco.AI/commit/958f041f26b1419994ec1825ff0506ac01e702a1)), closes [#791](https://github.com/umbraco/Umbraco.AI/issues/791)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.4.2...Umbraco.AI.Agent@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.
* **agent:** `@umbraco-ai/agent` moves to `@ag-ui/client` and `@ag-ui/core` 1.x. Approval resume entries now travel in `RunAgentInput.resume`, not `forwardedProps.resume`, so a custom `AgentTransport` or a direct `UaiHttpAgent.run` call must set `input.resume`. `EventType` drops the `THINKING_*` events and gains `SUBAGENT_*`; `ToolMessage.content` and `ToolCallResultEvent.content` are `string | ContentPart[]`; `RunFinishedOutcome` gains `cancelled`; `zod` is now a declared dependency.

### feat

* **core,agent,prompt,copilot-workspace:** Place entity actions in CMS 19 action groups ([b15e020](https://github.com/umbraco/Umbraco.AI/commit/b15e0203b57af7fe308cfe0009f44ba2a12988eb))
* **core,agent,prompt:** Group AI property actions under an AI action group ([03d6306](https://github.com/umbraco/Umbraco.AI/commit/03d6306230651949ae067ede736f670180a04bea))

### fix

* **agent,agent-ui,core:** Remove a guardrail-blocked answer and keep it out of history ([5074e51](https://github.com/umbraco/Umbraco.AI/commit/5074e512620d317bbd5f4b5115b8cf2c55a8e1c0)), closes [#712](https://github.com/umbraco/Umbraco.AI/issues/712) [#717](https://github.com/umbraco/Umbraco.AI/issues/717)
* **agent,agent-ui:** Cancel the whole turn with an abort signal ([d0ba4ad](https://github.com/umbraco/Umbraco.AI/commit/d0ba4ad0de293b161f8d9614afcaff82b8906eb4)), closes [#692](https://github.com/umbraco/Umbraco.AI/issues/692)
* **agent,agent-ui:** Stop the run when Cancel is pressed ([cf79ee4](https://github.com/umbraco/Umbraco.AI/commit/cf79ee4781c65c4339f5fc38d444a34bfe86ce81)), closes [#692](https://github.com/umbraco/Umbraco.AI/issues/692)
* **core,prompt,agent,conversations,search:** Run database migrations before other packages start ([72f391b](https://github.com/umbraco/Umbraco.AI/commit/72f391ba1e3a6f133b16d673bc487661e6818275))

## [18.4.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.4.1...Umbraco.AI.Agent@18.4.2) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.4.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.4.0...Umbraco.AI.Agent@18.4.1) (2026-10-26)

### fix

* **agent:** Apply user group denies to front-end tools ([32bb2a1](https://github.com/umbraco/Umbraco.AI/commit/32bb2a1ef20c77e3335a6b5c9b0f80243d2f87f1))

## [18.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.3.0...Umbraco.AI.Agent@18.4.0) (2026-10-19)

### feat

* **agent,agent-deploy:** Add starter prompts to the agent definition ([dce6fa1](https://github.com/umbraco/Umbraco.AI/commit/dce6fa1d6388b3dafad36eb11c4d3de5b5590071))
* **agent:** Route auto mode with Decision through a pluggable agent selector ([167799c](https://github.com/umbraco/Umbraco.AI/commit/167799cbd751644505c5788d1839356cdd15ebbe)), closes [#463](https://github.com/umbraco/Umbraco.AI/issues/463)
* **agent:** Route Copilot auto mode with a Decision choice ([8e2ebbf](https://github.com/umbraco/Umbraco.AI/commit/8e2ebbfae2deba3a08b39c70a0b4e3bafb5bb682))
* **agent:** Send the Copilot prompt as Decision state in auto mode ([3c7273d](https://github.com/umbraco/Umbraco.AI/commit/3c7273dd4f03d4c2dc56ebfffd71b72c24dba3a2))
* **agent:** Suggest starter prompts from an agent's instructions ([72a3550](https://github.com/umbraco/Umbraco.AI/commit/72a3550025e4916ada95928f0e53d80dfc42b57e))
* **core,prompt,agent:** Let packages create items with a known Id ([a781dd4](https://github.com/umbraco/Umbraco.AI/commit/a781dd4d1be3241e1d491eef28e1d3db31008970)), closes [#545](https://github.com/umbraco/Umbraco.AI/issues/545) [#544](https://github.com/umbraco/Umbraco.AI/issues/544)

### fix

* **core,agent,copilot-workspace:** Show the real reason when an AI management request fails ([0351908](https://github.com/umbraco/Umbraco.AI/commit/0351908373d8b2b1268912f43854b4bb9204338a))
* **core,agent,prompt:** Count agent and prompt runs, not every AI call in them ([60ec260](https://github.com/umbraco/Umbraco.AI/commit/60ec260e18453f2eba8af840ad9b5a450f903136)), closes [#564](https://github.com/umbraco/Umbraco.AI/issues/564)
* **core,agent:** Keep each AI call's runtime context to its own async flow ([eb1ff0c](https://github.com/umbraco/Umbraco.AI/commit/eb1ff0cd9e9e2f31a7c5f356f47192a03330e6ed))

## [18.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.2.0...Umbraco.AI.Agent@18.3.0) (2026-10-05)

### feat

* **agent-ui,agent:** Send the previous auto pick with each run ([aa41c24](https://github.com/umbraco/Umbraco.AI/commit/aa41c24b5d921e49eff22bd035fec5ae407385ae))
* **agent:** Add agent selector types and collection builder ([3e6c2c8](https://github.com/umbraco/Umbraco.AI/commit/3e6c2c815a5def5da3bc55a179aa5ebc8f12cebf))
* **agent:** Add AIAgentSelectedNotification ([3daf5c9](https://github.com/umbraco/Umbraco.AI/commit/3daf5c9456e9608bf933219ccf4c0b9f257e6d52))
* **agent:** Add LLMAgentSelector ([b077a7f](https://github.com/umbraco/Umbraco.AI/commit/b077a7fda0b797f463e3f1d85cee385a7ff262de))
* **agent:** Add opt-in StickyAgentSelector ([ab4ab57](https://github.com/umbraco/Umbraco.AI/commit/ab4ab57adf4f350ee41b7f029c16b43a3fa1dee2))
* **agent:** Add the agent selection service ([7591f89](https://github.com/umbraco/Umbraco.AI/commit/7591f89a3c28b782e11059e33b8584fee02b0ae9))
* **agent:** Publish AIAgentSelectedNotification and add AIAgentSelectorIds ([615651b](https://github.com/umbraco/Umbraco.AI/commit/615651b4d177e40958af0e55bea4dc3e835344e0))
* **agent:** Record the auto selector and reason in agent run audit metadata ([70eff88](https://github.com/umbraco/Umbraco.AI/commit/70eff88e7d57a4f4e3c52349511c1405fe3404a0))
* **agent:** Register LLMAgentSelector and proxy SelectAgentForPromptAsync ([afc5385](https://github.com/umbraco/Umbraco.AI/commit/afc53851cc1897bbe5d9972abf05892b4700cebc))
* **agent:** Route auto agent selection through IAIAgentSelectionService ([a210090](https://github.com/umbraco/Umbraco.AI/commit/a210090e3b00556fd9553fd9fa52216489fc5307))
* **core,agent:** Add tool executing and executed notifications ([739cc8c](https://github.com/umbraco/Umbraco.AI/commit/739cc8c51d784066f04cb183152d1752ff445bb6))

### fix

* **agent,copilot-workspace:** Require surface opt-in for explicitly named agents ([542f779](https://github.com/umbraco/Umbraco.AI/commit/542f7793491163a466d5ffb0aa21dafb53d688fb))
* **agent:** Report failed AG-UI runs as failed in the executed notification ([f3c2abd](https://github.com/umbraco/Umbraco.AI/commit/f3c2abd16c239e9685fd7560b1e9430fa8580be1))
* **agent:** Skip a selector that times out instead of failing auto selection ([1989754](https://github.com/umbraco/Umbraco.AI/commit/19897541f4dad8057ae7aaecc85095c578283d89))

## [18.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.2.0-rc.4...Umbraco.AI.Agent@18.2.0) (2026-10-01)

### feat

* **agent,automate:** Let Run Agent steps make changes that don't need approval ([8b896ee](https://github.com/umbraco/Umbraco.AI/commit/8b896ee8c4fb8a9f15297edf0d19b61f6af20e3f))
* **core,agent:** Only interrupt the editor for actions they can't undo themselves ([9ccebc8](https://github.com/umbraco/Umbraco.AI/commit/9ccebc8906fa8eea739ef6cdf66771d608524726))

### fix

* **agent,core:** Make client-ready dual-reachable to fix hanging agent-load promise ([635e5f2](https://github.com/umbraco/Umbraco.AI/commit/635e5f24ed8f28a9042ae9c121ed40602d99d015))
* **agent,frontend:** Show text instead of raw keys in agent delete prompts and labels ([b781bd7](https://github.com/umbraco/Umbraco.AI/commit/b781bd702705ff9c898bfd59edcc2750ef4e2a6e))
* **agent:** Clear stale "Calling <tool>..." status once its result arrives ([e8b5a83](https://github.com/umbraco/Umbraco.AI/commit/e8b5a831835565ba0412af6cce5fed5286ae1c20)), closes [#376](https://github.com/umbraco/Umbraco.AI/issues/376)
* **agent:** Fall back to surface id when no localization key exists ([fb912e3](https://github.com/umbraco/Umbraco.AI/commit/fb912e34c65c00981701c13f0b31aea398b84a8c)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **agent:** Keep multiple tool calls when no tool needs approval ([a825a26](https://github.com/umbraco/Umbraco.AI/commit/a825a26ce155c5f2e9db6d20ac3b990a824178e8))
* **agent:** Never leave a dangling tool_use behind an aborted or cancelled tool call ([96ff118](https://github.com/umbraco/Umbraco.AI/commit/96ff1185249ccf0a172481b6be320d67f08abd16)), closes [#381](https://github.com/umbraco/Umbraco.AI/issues/381)
* **agent:** Populate runtime context asynchronously on the Copilot chat path ([62dc072](https://github.com/umbraco/Umbraco.AI/commit/62dc072479a93ea4fd49ec126cad0efdd6406d5b))
* **agent:** Preserve GuardrailIds, Scope and AgentType on version rollback ([5bc0cdb](https://github.com/umbraco/Umbraco.AI/commit/5bc0cdb57435695b4113ec164d560507a27f86ae))
* **agent:** Report a clear error when a run hits the output token limit ([b660511](https://github.com/umbraco/Umbraco.AI/commit/b660511b863d00cd5a339afc127cf2e6cb4b281f)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)
* **agent:** Stop the agent picker looking up the empty GUID ([92e9d05](https://github.com/umbraco/Umbraco.AI/commit/92e9d05bd4e5d78ee354b0813506d4bcc3556c4f))
* **agent:** Tell the model the user declined a denied tool call ([2c244a2](https://github.com/umbraco/Umbraco.AI/commit/2c244a256118bd516007554bb5b96d066f68aa36))
* **agent:** Tell the user which guardrail blocked a reply instead of a generic error ([7751b89](https://github.com/umbraco/Umbraco.AI/commit/7751b894f38cf014df43e324c7f1fce08b16a4fc))
* **core,agent,copilot:** Add missing tool and surface translations ([c242b61](https://github.com/umbraco/Umbraco.AI/commit/c242b6122f43d61c41297ef6896a3efa971884de)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core,agent:** Turn on throwOnError so a failed request always shows a notification ([ff9cb17](https://github.com/umbraco/Umbraco.AI/commit/ff9cb17b4bec6515ce23a26d71f61e9510550543))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([edadf41](https://github.com/umbraco/Umbraco.AI/commit/edadf41d9a20c38d16cbda44336a57d99edc0d4c))

### refactor

* **copilot-workspace,agent:** Simplify the restored-message mapper ([b597959](https://github.com/umbraco/Umbraco.AI/commit/b59795914561d01dd4dfbf82992757a0fb43ae2e))
* **core,agent:** Replace async runtime-context plumbing with a sync file-extraction path ([c76c8ce](https://github.com/umbraco/Umbraco.AI/commit/c76c8ced9b46a65a715415bf1641c147ac4d0440))

## [18.2.0-rc.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.2.0-rc.3...Umbraco.AI.Agent@18.2.0-rc.4) (2026-09-16)

### fix

* **agent,anthropic:** Stop the volatile runtime context from poisoning the cached prompt prefix ([5b48997](https://github.com/umbraco/Umbraco.AI/commit/5b48997a283d6dd63fc45b7f5fa0081c17cd89a9)), closes [#382](https://github.com/umbraco/Umbraco.AI/issues/382)
* **agent,copilot-workspace:** Load persisted session state before other scoped DB work ([07f2a9d](https://github.com/umbraco/Umbraco.AI/commit/07f2a9d0b546c407002b4ac411708eec99fa0aec)), closes [umbraco/Umbraco.AI#375](https://github.com/umbraco/Umbraco.AI/issues/375)
* **agent,copilot-workspace:** Stop duplicate/stale conversation history on reconnect ([2fa3e7a](https://github.com/umbraco/Umbraco.AI/commit/2fa3e7ac4866bc3067592ea14092a5134497f19e)), closes [umbraco/Umbraco.AI#375](https://github.com/umbraco/Umbraco.AI/issues/375)
* **agent,copilot:** Stop a restored/aborted thread ever holding a dangling tool_use ([c3accf4](https://github.com/umbraco/Umbraco.AI/commit/c3accf45298b7c9e61f169c1f839a69bb2bed823)), closes [#381](https://github.com/umbraco/Umbraco.AI/issues/381)
* **agent:** Clear stale "Calling <tool>..." status once its result arrives ([921be67](https://github.com/umbraco/Umbraco.AI/commit/921be67441f495b7a5245ca3eaa440c89a562c53)), closes [#376](https://github.com/umbraco/Umbraco.AI/issues/376)
* **agent:** Keep the runtime-context prompt in the audit trail after the Instructions move ([6e7178b](https://github.com/umbraco/Umbraco.AI/commit/6e7178b1bbd161ab6addc5c9e1e8e4f36a097d8b)), closes [#382](https://github.com/umbraco/Umbraco.AI/issues/382)

### refactor

* **agent,anthropic:** Carry the volatile prompt as a trailing message, not via Instructions ([8d11d0d](https://github.com/umbraco/Umbraco.AI/commit/8d11d0d6fcfcb1c03c7e15eb0b37bc9855e99aa4))
* **agent:** Declare the audited runtime-context prompt via LogKeys, not a ChatOptions marker ([12958f9](https://github.com/umbraco/Umbraco.AI/commit/12958f9b18099253a6511503fea1ec76810c7a62))
* **agent:** Split the instructions swap into two clearly-named steps ([b448d25](https://github.com/umbraco/Umbraco.AI/commit/b448d25e5c6d69a13b414de4498446248a671cac))

## [18.2.0-rc.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.2.0-rc.2...Umbraco.AI.Agent@18.2.0-rc.3) (2026-09-08)

### fix

* **agent:** Bind persisted agent runs to their session so history persists ([b975543](https://github.com/umbraco/Umbraco.AI/commit/b97554301437fd884072f3c1a8d56d9b6977aed4))
* **agent:** Catch a failed chat-attachment fetch instead of an unhandled rejection ([6b1d6aa](https://github.com/umbraco/Umbraco.AI/commit/6b1d6aa470aba69faa5dc91fbf52b326d9be214d))
* **agent:** Resolve dangling approvals and unsafe session-save in persisted runs ([b6c6a60](https://github.com/umbraco/Umbraco.AI/commit/b6c6a60a3c35f9a5407a9050ba5599807f11e106))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([5e43987](https://github.com/umbraco/Umbraco.AI/commit/5e43987702f7e4f0cc3c3518b3be9cb7bfa1518e))

### refactor

* **agent:** Share the dangling-approval-denial logic between AG-UI and persisted paths ([d9eb85f](https://github.com/umbraco/Umbraco.AI/commit/d9eb85f14d322d988406b318030c428ea4f6ffc6))

## [18.2.0-rc.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.2.0-rc.1...Umbraco.AI.Agent@18.2.0-rc.2) (2026-08-22)

### fix

* **agent,copilot-workspace:** Auto-deny an approval left dangling by a reload ([0b8f3bd](https://github.com/umbraco/Umbraco.AI/commit/0b8f3bddb5a44cc5eb7e378fe3afcf9887b2f16d))
* **agent:** Fix stale DescribeInvocation cref left over from the async rename ([60114b3](https://github.com/umbraco/Umbraco.AI/commit/60114b3b93d5a45bc623e9d55defc39cf557c14e))

## [18.2.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.1.4...Umbraco.AI.Agent@18.2.0-rc.1) (2026-08-18)

### feat

* **agent, agent-ui:** Add pluggable conversation strategy to the run controller (B8) ([c13a55d](https://github.com/umbraco/Umbraco.AI/commit/c13a55d0c9b0af51e38251b4b7fadc69f14d4c09))
* **agent,conversations:** Rehydrate HITL approvals from persisted history (B2) ([e741206](https://github.com/umbraco/Umbraco.AI/commit/e7412067d7b49155288414b31cdd04327cc23cca))
* **agent,copilot:** Lock destructive backend tools out of the contextual copilot surface ([7ffa73d](https://github.com/umbraco/Umbraco.AI/commit/7ffa73dd92bf2b25e08b70aaf8502520304b61d7))
* **agent:** Add ChatHistoryProvider attach overload to IAIAgentFactory (S1) ([33ecc2b](https://github.com/umbraco/Umbraco.AI/commit/33ecc2b25778a5a61f4d92355b7ac5d0190e4a84))
* **agent:** Add surface/conversation seams for persisted chat (S19) ([df16d79](https://github.com/umbraco/Umbraco.AI/commit/df16d794d9680e593957d95c892192a9b7d6944a))
* **agent:** Wire conversation-history binding through agent execution (A) ([8dc40f8](https://github.com/umbraco/Umbraco.AI/commit/8dc40f8ab935d6707e8e79e4437e307a06e5785e))
* **openai,agent,core:** Run OpenAI statelessly when caller manages chat history ([db1b689](https://github.com/umbraco/Umbraco.AI/commit/db1b689d86cd14ce62dbed3f1f3e5c48ce86854a))

### fix

* **agent,conversations:** Lead every agent request with the runtime-context system message ([544459d](https://github.com/umbraco/Umbraco.AI/commit/544459da5224805595769ecb2c0683f22adc07a6))
* **agent,copilot-workspace:** Stop double-storing attachment bytes in conversation history ([3c6390a](https://github.com/umbraco/Umbraco.AI/commit/3c6390a39e7b7d1ab3de526c327d60ab01e247af))
* **agent,copilot-workspace:** Stop the file retention sweep aging out live persisted conversations ([3be517c](https://github.com/umbraco/Umbraco.AI/commit/3be517c039369084a241466b5a5f1c69786641b9))
* **agent:** Cache a confirmed-alive thread so the sweep stops re-asking every hour ([fdfbed2](https://github.com/umbraco/Umbraco.AI/commit/fdfbed24928f993ce5dddcefb5b4b9c64ef727ad))
* **agent:** Keep filenames and remote links when converting back to AG-UI ([9593301](https://github.com/umbraco/Umbraco.AI/commit/95933016359942e6ec0e9cbebae3bbc26806aeb0))
* **agent:** Resolve tool permissions once per agent execution ([67299d0](https://github.com/umbraco/Umbraco.AI/commit/67299d055315be237e50f8540dca6741d8c3aa21))
* **agent:** Restore controller activation for the AG-UI stream endpoint ([40958ae](https://github.com/umbraco/Umbraco.AI/commit/40958aed36306703b1e304cde881f48f3587d07a))
* **agent:** Treat dimensionless surfaces as unscoped in AIAgentScopeValidator ([45ca470](https://github.com/umbraco/Umbraco.AI/commit/45ca4701ac71424ee5104580a5dea11119cb4624)), closes [#4](https://github.com/umbraco/Umbraco.AI/issues/4)
* **core,agent,agent-ui,copilot,copilot-workspace,ci:** Stop leaking internal components into the shared entry file (#327) ([990a987](https://github.com/umbraco/Umbraco.AI/commit/990a9879fec349f8d2f2b337bb581fbe5272c45c)), closes [#327](https://github.com/umbraco/Umbraco.AI/issues/327) [#324](https://github.com/umbraco/Umbraco.AI/issues/324) [#324](https://github.com/umbraco/Umbraco.AI/issues/324)
* **core,agent:** Pass the real filename to file processing handlers ([ed64bfa](https://github.com/umbraco/Umbraco.AI/commit/ed64bfafd824d4f6dfaf446d50bd8a5b36a188c5)), closes [#304](https://github.com/umbraco/Umbraco.AI/issues/304)

### refactor

* **core,agent,copilot-workspace:** Render entity pickers as flat rows ([601fadb](https://github.com/umbraco/Umbraco.AI/commit/601fadb0b33aeb9c27fbde4b774bd000e0e4f5a6))

## [18.1.7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.1.6...Umbraco.AI.Agent@18.1.7) (2026-09-24)

### fix

* **agent:** Clear stale "Calling <tool>..." status once its result arrives ([e8b5a83](https://github.com/umbraco/Umbraco.AI/commit/e8b5a831835565ba0412af6cce5fed5286ae1c20)), closes [#376](https://github.com/umbraco/Umbraco.AI/issues/376)
* **agent:** Fall back to surface id when no localization key exists ([fb912e3](https://github.com/umbraco/Umbraco.AI/commit/fb912e34c65c00981701c13f0b31aea398b84a8c)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **agent:** Never leave a dangling tool_use behind an aborted or cancelled tool call ([96ff118](https://github.com/umbraco/Umbraco.AI/commit/96ff1185249ccf0a172481b6be320d67f08abd16)), closes [#381](https://github.com/umbraco/Umbraco.AI/issues/381)
* **agent:** Preserve GuardrailIds, Scope and AgentType on version rollback ([5bc0cdb](https://github.com/umbraco/Umbraco.AI/commit/5bc0cdb57435695b4113ec164d560507a27f86ae))
* **agent:** Report a clear error when a run hits the output token limit ([b660511](https://github.com/umbraco/Umbraco.AI/commit/b660511b863d00cd5a339afc127cf2e6cb4b281f)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)
* **core,agent,copilot:** Add missing tool and surface translations ([c242b61](https://github.com/umbraco/Umbraco.AI/commit/c242b6122f43d61c41297ef6896a3efa971884de)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)

## [18.1.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.1.4...Umbraco.AI.Agent@18.1.6) (2026-09-10)

### fix

* **agent,core:** Make client-ready dual-reachable to fix hanging agent-load promise ([635e5f2](https://github.com/umbraco/Umbraco.AI/commit/635e5f24ed8f28a9042ae9c121ed40602d99d015))
* **agent:** Populate runtime context asynchronously on the Copilot chat path ([62dc072](https://github.com/umbraco/Umbraco.AI/commit/62dc072479a93ea4fd49ec126cad0efdd6406d5b))
* **core,agent:** Turn on throwOnError so a failed request always shows a notification ([ff9cb17](https://github.com/umbraco/Umbraco.AI/commit/ff9cb17b4bec6515ce23a26d71f61e9510550543))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([edadf41](https://github.com/umbraco/Umbraco.AI/commit/edadf41d9a20c38d16cbda44336a57d99edc0d4c))

## [18.1.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.1.3...Umbraco.AI.Agent@18.1.4) (2026-08-17)

### feat

* **agent:** Serve conversation files through the authenticated API ([8ba7341](https://github.com/umbraco/Umbraco.AI/commit/8ba73417e2a3de17c29cc64e1baf3e34f69af9cd))

### fix

* **agent:** Fall back to the plain URL for non-stored images ([1e06398](https://github.com/umbraco/Umbraco.AI/commit/1e06398f5d7affc43412762a1ed9e0f63c7a796b))
* **agent:** Store conversation uploads outside the web root ([5181558](https://github.com/umbraco/Umbraco.AI/commit/518155806c7bc4b119248c7e11996f76c621695f))
* **core,agent,prompt,copilot:** Stop leaking internal components into the shared entry file (#325) ([0d176e7](https://github.com/umbraco/Umbraco.AI/commit/0d176e779e6e440a9831466b841dc10954d9e8b7)), closes [#325](https://github.com/umbraco/Umbraco.AI/issues/325) [#324](https://github.com/umbraco/Umbraco.AI/issues/324)

## [18.1.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.1.1...Umbraco.AI.Agent@18.1.3) (2026-08-11)

### fix

* **agent,conversations:** Lead every agent request with the runtime-context system message ([544459d](https://github.com/umbraco/Umbraco.AI/commit/544459da5224805595769ecb2c0683f22adc07a6))
* **agent:** Keep filenames and remote links when converting back to AG-UI ([9593301](https://github.com/umbraco/Umbraco.AI/commit/95933016359942e6ec0e9cbebae3bbc26806aeb0))
* **agent:** Resolve tool permissions once per agent execution ([67299d0](https://github.com/umbraco/Umbraco.AI/commit/67299d055315be237e50f8540dca6741d8c3aa21))
* **agent:** Restore controller activation for the AG-UI stream endpoint ([40958ae](https://github.com/umbraco/Umbraco.AI/commit/40958aed36306703b1e304cde881f48f3587d07a))
* **agent:** Treat dimensionless surfaces as unscoped in AIAgentScopeValidator ([45ca470](https://github.com/umbraco/Umbraco.AI/commit/45ca4701ac71424ee5104580a5dea11119cb4624)), closes [#4](https://github.com/umbraco/Umbraco.AI/issues/4)
* **core,agent:** Pass the real filename to file processing handlers ([ed64bfa](https://github.com/umbraco/Umbraco.AI/commit/ed64bfafd824d4f6dfaf446d50bd8a5b36a188c5)), closes [#304](https://github.com/umbraco/Umbraco.AI/issues/304)

### refactor

* **core,agent,copilot-workspace:** Render entity pickers as flat rows ([601fadb](https://github.com/umbraco/Umbraco.AI/commit/601fadb0b33aeb9c27fbde4b774bd000e0e4f5a6))

## [18.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.1.0...Umbraco.AI.Agent@18.1.1) (2026-07-27)

### fix

* **agent:** Apply profile Temperature and MaxTokens to agent runtime (#256) (#257) ([48f8fe4](https://github.com/umbraco/Umbraco.AI/commit/48f8fe404e202d6acd051707bf38072d2326b73f)), closes [#256](https://github.com/umbraco/Umbraco.AI/issues/256) [#257](https://github.com/umbraco/Umbraco.AI/issues/257)

## [18.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@18.0.0...Umbraco.AI.Agent@18.1.0) (2026-07-06)

### feat

* **agent,approval:** Route approval resume entries to ToolApprovalResponseContent ([6ec852f](https://github.com/umbraco/Umbraco.AI/commit/6ec852f3c2a42706ffbf74d2a29937b2b9861b90))
* **agent:** Add AGUIInterruptKind and approval interrupt emission ([e93707f](https://github.com/umbraco/Umbraco.AI/commit/e93707f9bdf36291ec7def22d9907e7990419340))
* **agent:** Add ApprovalPolicy for non-interactive agent callers ([2f89469](https://github.com/umbraco/Umbraco.AI/commit/2f894692e129afa687aef218b3d2a691dc4412b3))
* **agent:** Detect ToolApprovalRequestContent in stream and register human_approval interrupt ([3316787](https://github.com/umbraco/Umbraco.AI/commit/33167878a42ea997b6163896105bae233d18cbae))
* **agent:** Wrap destructive backend tools in ApprovalRequiredAIFunction ([6683266](https://github.com/umbraco/Umbraco.AI/commit/6683266dc54be79ab08a712ea4486cf0457194fe))

### fix

* **agent,agent-ui:** Wire human_approval resume entries to backend ([f789e83](https://github.com/umbraco/Umbraco.AI/commit/f789e83b1c66f89d2d82903cb2156fd4f7a4f6c3))
* **agent:** Make AGUIMessage introspectable so OpenAPI emits its model ([5a43c33](https://github.com/umbraco/Umbraco.AI/commit/5a43c334d1f1cfe609c227233659ebb91e15a1d1)), closes [#216](https://github.com/umbraco/Umbraco.AI/issues/216)
* **agent:** Send lowercase resume status to match AG-UI wire contract ([a1f43df](https://github.com/umbraco/Umbraco.AI/commit/a1f43df37b3cb7bdba1c27450851a9b0e0dc3e0e))

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.0.0...Umbraco.AI.Agent@18.0.0) (2026-06-25)

### fix

* **agent,frontend:** Split agent-type condition alias into its own module ([54dde74](https://github.com/umbraco/Umbraco.AI/commit/54dde74565ac72ffa8da6737d127b9813c245030))

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.10.4...Umbraco.AI.Agent@17.0.0) (2026-06-22)

### ⚠ BREAKING CHANGE

* **agent:** Adopt AG-UI typed multimodal content (image/audio/video/document)

### feat

* **agent:** Add usage telemetry provider for CMS telemetry report ([85cff80](https://github.com/umbraco/Umbraco.AI/commit/85cff8011c1d8eb67ccfa8406c7a33d895f76f92))
* **core,agent,prompt,search:** Use dedicated connection for custom AI connection strings ([ca01d98](https://github.com/umbraco/Umbraco.AI/commit/ca01d98c4c76b471c736a47659cfcab99a3733bd)), closes [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)
* **core,agent:** Track extension point adoption with system/custom classification ([4029503](https://github.com/umbraco/Umbraco.AI/commit/402950308b2e5f1d717eeb48fdcaefbe9f4aa337))
* **core,agent:** Track per-surface agent counts for surface adoption ([76a762d](https://github.com/umbraco/Umbraco.AI/commit/76a762d3829763ea908968897aa5dda7f4761257))
* **core,prompt,agent:** Add usage-by-feature telemetry and generic extension sweep ([df287c7](https://github.com/umbraco/Umbraco.AI/commit/df287c7d9767ccc6273a78a256ac3244a1ac9b7c))

### fix

* **agent-ui,agent:** Align frontend-tool interrupt reason with server ([018b0d8](https://github.com/umbraco/Umbraco.AI/commit/018b0d800ce9c7701f40f07776b92be2af5396fb))
* **agent:** Correct post-merge AG-UI drift ([9873e51](https://github.com/umbraco/Umbraco.AI/commit/9873e51277bd53d8a1602bc9130d84944ae76bd5))
* **agent:** Forward AG-UI tool metadata to server ([891eeb0](https://github.com/umbraco/Umbraco.AI/commit/891eeb04193085caff356552a1345916ad1a5a6b))
* **core,agent:** Restrict system extension classification to Umbraco.AI assemblies ([87d66b3](https://github.com/umbraco/Umbraco.AI/commit/87d66b35b29cbccd687f30bae88e4aa45a6d7d70))
* **providers, agent, anthropic:** Classify provider errors for friendly chat messages ([8f71209](https://github.com/umbraco/Umbraco.AI/commit/8f712099ca3479774e7d011152ed93276642e8dd)), closes [#174](https://github.com/umbraco/Umbraco.AI/issues/174) [#174](https://github.com/umbraco/Umbraco.AI/issues/174)
* **providers, agent, anthropic:** Route error classification through per-provider client decorators ([3c9b8d6](https://github.com/umbraco/Umbraco.AI/commit/3c9b8d655e87219927e33dee921e057392fd13e7)), closes [#174](https://github.com/umbraco/Umbraco.AI/issues/174)

### refactor

* **agent:** Adopt AG-UI Tool.metadata, drop forwardedProps.toolMetadata side-channel ([fbfa030](https://github.com/umbraco/Umbraco.AI/commit/fbfa030439b9f07c4c64d08b27be8f3347f955db))
* **agent:** Adopt AG-UI typed multimodal content (image/audio/video/document) ([b09c722](https://github.com/umbraco/Umbraco.AI/commit/b09c7228eb35186139d702f0d3ab24eb4f1dcf7f))
* **agent:** Adopt SDK-native RunFinished outcome and Interrupt types ([787c8bc](https://github.com/umbraco/Umbraco.AI/commit/787c8bccff4ae894ad29abc4394a4ea20084f87b))
* **agent:** Align RUN_FINISHED, STATE_SNAPSHOT, STATE_DELTA with AG-UI spec ([6f31dc3](https://github.com/umbraco/Umbraco.AI/commit/6f31dc327fe13586a516141248807ef354c87415))
* **agent:** Align RunAgentInput.resume with AG-UI spec array shape ([e58c2be](https://github.com/umbraco/Umbraco.AI/commit/e58c2be9c92e6717c3e749e98022e7df3f93e03d))
* **agent:** Simplify AG-UI multimodal model after /simplify review ([16dfef9](https://github.com/umbraco/Umbraco.AI/commit/16dfef9ce7dd0c45425896c3bab5f6c456a55363))
* **agent:** Spec-align AGUIMessage, AGUIToolCall, ActivitySnapshot, deltas, role enum ([e4a9328](https://github.com/umbraco/Umbraco.AI/commit/e4a9328c16cabccd7ec4e6a2d0260d800146713c))
* **agent:** Spec-narrow role types on text-message and tool-result events ([fd22e59](https://github.com/umbraco/Umbraco.AI/commit/fd22e592ce88596529db120a8be0966e701e9c57))
* **agent:** Type ToolCallResultEvent.Role as a single-value AGUIToolCallRole enum ([4d4630b](https://github.com/umbraco/Umbraco.AI/commit/4d4630bef92addab09bba22b03c1f3659fa693f8))

## [1.10.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.10.3...Umbraco.AI.Agent@1.10.4) (2026-06-04)

### Internal

* Rebuilt against the Umbraco.AI 1.14.0 editable-model service refactor.

## [1.10.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.10.2...Umbraco.AI.Agent@1.10.3) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.10.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.10.0...Umbraco.AI.Agent@1.10.2) (2026-05-20)

### Internal

* Bump `Microsoft.Agents.AI` and `Microsoft.Agents.AI.Workflows` to 1.6.1 to pick up patched `OpenTelemetry.Api` 1.15.3 (clears advisory on 1.13.x).
* Bump to align with Umbraco.AI 1.12.0.

## [1.10.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.9.0...Umbraco.AI.Agent@1.10.0) (2026-05-14)

### fix

* **agent:** Surface ErrorContent in AG-UI stream instead of dropping silently ([ffc2548](https://github.com/umbraco/Umbraco.AI/commit/ffc2548fdbdd6ce93f21bd5020cb51db5f6befd4))
* **automate, agent:** Persist RunId/ThreadId in Automate audit logs ([ad0117f](https://github.com/umbraco/Umbraco.AI/commit/ad0117fec6daf37a446f2805611f1c948368cd5a)), closes [#168](https://github.com/umbraco/Umbraco.AI/issues/168)

### Internal

* Bump `Microsoft.Agents.AI` and `Microsoft.Agents.AI.Workflows` minimum to 1.6.0.

## [1.9.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.8.0...Umbraco.AI.Agent@1.9.0) (2026-04-30)

### feat

* **agent,automate:** Add agent run completed/failed triggers ([88194e7](https://github.com/umbraco/Umbraco.AI/commit/88194e70e2ffcbd2bd5605d66215f59909cf71eb))
* **chat,agent,core:** Add With/Set Contexts and Guardrails on inline builders ([2e0c446](https://github.com/umbraco/Umbraco.AI/commit/2e0c446eacbb0bb14c836792322e10abdf152b87))

### fix

* **core,agent,prompt:** Bind default response interceptors with silent 401 refresh on generated clients ([dd529ab](https://github.com/umbraco/Umbraco.AI/commit/dd529abae106c813ce8fe41c9b93792571e80517))

## [1.8.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.7.0...Umbraco.AI.Agent@1.8.0) (2026-04-16)

### feat

* **agent:** Add agent picker property editor and API endpoint for Automate integration ([2709a3d](https://github.com/umbraco/Umbraco.AI/commit/2709a3dd64a05bf627a0845796490f34be4c8e4b))

### fix

* **core,prompt,agent,search:** Fix EF Core migrations failing on startup ([51069e9](https://github.com/umbraco/Umbraco.AI/commit/51069e955c96c4dba4b6cd43aa3634e7d5d5f930)), closes [#121](https://github.com/umbraco/Umbraco.AI/issues/121)

## [1.7.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.6.0...Umbraco.AI.Agent@1.7.0) (2026-04-08)

* Add custom connection string and per-product migrations history table (#117) ([237e545](https://github.com/umbraco/Umbraco.AI/commit/237e54568f6297a62d9649732735cfd248d25ca9)), closes [#117](https://github.com/umbraco/Umbraco.AI/issues/117) [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)
* Add structured output support for chat and agents (#118) ([48f68d2](https://github.com/umbraco/Umbraco.AI/commit/48f68d29ff15bf6c80ce261fcd7037ddf9d513b4)), closes [#118](https://github.com/umbraco/Umbraco.AI/issues/118)

### feat

* **core,agent:** Add speech-to-text management API endpoint ([d92c550](https://github.com/umbraco/Umbraco.AI/commit/d92c550c4b62bcabb8c4a3aab24304827f759a3d))

## [1.6.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.5.0...Umbraco.AI.Agent@1.6.0) (2026-03-26)

### ⚠ BREAKING CHANGE

* **agent:** AIEmbeddedAgentBuilder renamed to AIInlineAgentBuilder.
CreateEmbeddedAgentAsync, RunEmbeddedAgentAsync, StreamEmbeddedAgentAsync
renamed to CreateInlineAgentAsync, RunInlineAgentAsync,
StreamInlineAgentAsync.

### feat

* **agent:** Add embedded agent support for programmatic agent execution ([fa0f906](https://github.com/umbraco/Umbraco.AI/commit/fa0f906c3cb498cbb260be696145dc18f6a7da5c))
* **agent:** Add file uploads and AI processing implementation (#102) ([4dec0d8](https://github.com/umbraco/Umbraco.AI/commit/4dec0d84ecc7990643b9075cfe85317509dfc002)), closes [#102](https://github.com/umbraco/Umbraco.AI/issues/102)
* **agent:** Add headless RunAgentAsync and StreamAgentAsync for persisted agents ([521ceb1](https://github.com/umbraco/Umbraco.AI/commit/521ceb1af46ddfc31cb22c24924724265e1b947b))
* **agent:** Rename embedded agent API to inline agent ([d7b2540](https://github.com/umbraco/Umbraco.AI/commit/d7b2540a95b197a8dba034d2eb4fcc978140e83f))
* **core,agent:** Add alias-based WithProfile and WithGuardrails to inline builders ([ff75a6d](https://github.com/umbraco/Umbraco.AI/commit/ff75a6db612e7dc153824a0764fccd7ee9e2db23))
* **core,agent:** Add ChatOptions override support for inline executions ([abf7557](https://github.com/umbraco/Umbraco.AI/commit/abf75570cebe641f01e02fbeb04f13941551fcde))

### fix

* **agent:** Include error message in RUN_FINISHED event ([1cee179](https://github.com/umbraco/Umbraco.AI/commit/1cee179b810ddb5d58c78bdb54d887ee18c0855c))

## [1.5.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.4.0...Umbraco.AI.Agent@1.5.0) (2026-03-16)

### feat

* **core,agent,agent-deploy:** Generalize guardrail evaluators and promote GuardrailIds to agent level ([8371869](https://github.com/umbraco/Umbraco.AI/commit/8371869be6d3d84d8f2451f111d7086dc07e4aa9))
* **core,agent:** Add classifier chat profile setting for agent routing ([c416145](https://github.com/umbraco/Umbraco.AI/commit/c41614519de91374fcb84a26f1dea269825c17e4))
* **core,prompt,agent:** Add Governance tab to profile, prompt, and agent workspaces ([9983fdd](https://github.com/umbraco/Umbraco.AI/commit/9983fddf3f06b796230f263774ad25660d71307a))
* **core,prompt,agent:** Add guardrail integrations for Prompt, Agent, and Tests ([b3a9b04](https://github.com/umbraco/Umbraco.AI/commit/b3a9b045d5d2e33d2da3de5bc2bf4843911d15c1))
* **core,prompt,agent:** Show guardrail name in evaluation results and support delete by alias ([ff4cf0b](https://github.com/umbraco/Umbraco.AI/commit/ff4cf0bcab19e2ebd949080023b3e741dbd9c0c3))

### fix

* **agent:** Handle missing classifier profile with try-catch instead of dead null check ([836f77c](https://github.com/umbraco/Umbraco.AI/commit/836f77c918c83e65f2e85a9a09600eec12044972))
* **core,agent,prompt:** Fix SQLite migration NullReferenceException in Development mode ([44306b9](https://github.com/umbraco/Umbraco.AI/commit/44306b9abc7bbe1846c7b3e5a88d2487f2b9c549))
* **core,prompt,agent,copilot:** Add white-space nowrap to all uui-tag elements ([e4e9c04](https://github.com/umbraco/Umbraco.AI/commit/e4e9c04e3cbe7eb1c8782c20915032081d421f55))
* **core,prompt,agent:** Fix UI labels, noResults localization key, and regenerate API clients ([dde99b2](https://github.com/umbraco/Umbraco.AI/commit/dde99b2770c675afc8b7979a3b737f06558bdaee))

### refactor

* **agent:** Reorder agent governance tab to show tool permissions before guardrails ([21c933c](https://github.com/umbraco/Umbraco.AI/commit/21c933c15ba58fc8847d91e08c45b56219604008))
* **core,agent,prompt:** Move ConfigureDatabaseProvider to DbContext classes ([6f086dd](https://github.com/umbraco/Umbraco.AI/commit/6f086dd17b4aedb9be0f7594e0fe40aa50ca03d8))
* **core,agent,prompt:** Remove redundant DataDirectory resolution from migration handlers ([b089bf1](https://github.com/umbraco/Umbraco.AI/commit/b089bf1b7e8da0eeaf9b2904c9cf2ca656342324))
* **core,agent,prompt:** Simplify migration handler fix and correct root cause diagnosis ([c2dc3ec](https://github.com/umbraco/Umbraco.AI/commit/c2dc3ec43f99911a61e9e3737427e5ad6ffc62b7))

## [1.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.3.1...Umbraco.AI.Agent@1.4.0) (2026-03-12)

### feat

* **agent:** Add Agent test feature for AI Testing ([e8482a5](https://github.com/umbraco/Umbraco.AI/commit/e8482a56b761c99b3302bf5fba3658074712e9b6))
* **agent:** Add Orchestrated Agents using MAF (#88) ([5f57d90](https://github.com/umbraco/Umbraco.AI/commit/5f57d9020c4c115712cc4cc62adb92145b1291e0)), closes [#88](https://github.com/umbraco/Umbraco.AI/issues/88)
* **agent:** Add test feature entity repository ([ec6bcb5](https://github.com/umbraco/Umbraco.AI/commit/ec6bcb5b9d5f8792f3f92e8df80d50a87258e89f))
* **agent:** Hide orchestrated agent option when no workflows are registered ([7a9799e](https://github.com/umbraco/Umbraco.AI/commit/7a9799e0bd7bf46f5e6ac716813a487cc8a09128))
* **prompt,agent:** Add execution options for test framework ([340fa18](https://github.com/umbraco/Umbraco.AI/commit/340fa1848a4709daaef7cba6fba52a7f4ea05bcf))

### fix

* **agent:** Fix agent test transcript missing messages ([886cb69](https://github.com/umbraco/Umbraco.AI/commit/886cb695215adc277baf33d96eb925a77ede7075))
* **agent:** Update AgentTestFeature to use correct AGUI event properties ([815297e](https://github.com/umbraco/Umbraco.AI/commit/815297e874843285bf28db7f7537ce05de6a35bb))
* **core,agent:** Resolve build errors after dev merge ([75ff4c1](https://github.com/umbraco/Umbraco.AI/commit/75ff4c1e33b0e9cc844aa643613adc975c27b6ae))
* **core,prompt,agent:** Fix test feature config deserialization and transcript accuracy ([a0205c4](https://github.com/umbraco/Umbraco.AI/commit/a0205c4e9e0631e3857f6168e4318514fc947228))
* **core,prompt,agent:** Fix test feature repository matching ([6481cbf](https://github.com/umbraco/Umbraco.AI/commit/6481cbf6ca689465aaf58b924403932ede9d3258))
* **prompt,agent:** Fix build errors from Core API changes ([344b5c3](https://github.com/umbraco/Umbraco.AI/commit/344b5c341cbc3247c8c7b28ddcba23f970edcb7b))

### refactor

* **agent,prompt:** Simplify test target resolution to use TestTargetId directly ([b008c16](https://github.com/umbraco/Umbraco.AI/commit/b008c16ca48e3c3a2294c17b3accba6ef08fb9db))
* **core,agent,prompt:** Standardize pagination to use tuples ([a9eb52c](https://github.com/umbraco/Umbraco.AI/commit/a9eb52ca613a4ef0ecc6dd3cbede50f3ac53706d))
* **core,agent,prompt:** Use JsonElement for test case data ([dd5c2f0](https://github.com/umbraco/Umbraco.AI/commit/dd5c2f02be1c024bc1ad804c348edf080c47dcac))
* **core,prompt,agent:** Remove AITestCase wrapper class ([b0bbd33](https://github.com/umbraco/Umbraco.AI/commit/b0bbd33350d1aa24aac17d25c507beed292ec915))
* **core,prompt,agent:** Use strong types and consistent JSON serializer options ([e26d786](https://github.com/umbraco/Umbraco.AI/commit/e26d786a023862bdfca899bf7bc31374c2b1f63c))

## [1.3.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.3.0...Umbraco.AI.Agent@1.3.1) (2026-03-04)

## [1.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.2.0...Umbraco.AI.Agent@1.3.0) (2026-03-02)

### feat

* **agent:** Add profile deletion protection for agents ([c51bd6d](https://github.com/umbraco/Umbraco.AI/commit/c51bd6d4c108d7245996ed855f3356d1c0ccebf3))
* **agent:** Add Umbraco.AI.Deploy.Agent package ([ada4347](https://github.com/umbraco/Umbraco.AI/commit/ada434714ff511f44252a65071a2be1647317ed0))

### fix

* **core,prompt,agent:** Fix compilation errors in Deploy packages ([3efbbb2](https://github.com/umbraco/Umbraco.AI/commit/3efbbb2cd780624419f9e069e5996f10494bd843))

## [1.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.1.0...Umbraco.AI.Agent@1.2.0) (2026-02-17)

### ⚠ Breaking change

* **core,agent:** from previous approach: Now distinguishes between context-bound
and cross-context tools based on ForEntityTypes declaration.

**Context-bound tools (filtered by entity type):**
- Backend tools with ForEntityTypes declared (e.g., content-read, media-write)
- Frontend tools with scopes that declare ForEntityTypes
- Only sent to LLM when editing matching entity types

**Cross-context tools (always available):**
- Backend tools without ForEntityTypes (e.g., search, navigation)
- Frontend tools without scopes or with scopes lacking ForEntityTypes
- Always sent to LLM regardless of current context

**Rationale:**
User could be editing a document but ask "show me media" - media tools should
be available. But frontend tools operating on current entity (e.g., set property)
should only appear when editing compatible entity types.

**LLM Context Awareness:**
Runtime context is already injected via AIRuntimeContextInjectingChatMiddleware,
providing entity type, section, user info. LLM uses this to make informed tool
choices without hard filtering cross-context tools.

Updated:
- AIToolContextFilter: Only filters by entity type (removed section filtering)
- AIAgentFactory: Added FilterFrontendToolsByContext for frontend tools
- Comments clarify context-bound vs cross-context distinction

### ⚠ BREAKING CHANGE

* **core,agent:** Backend tools no longer filtered by context

**Section Context:**
- SectionContextContributor now adds system message to inform LLM
- Format: "## Current Section\nThe user is currently in the 'content' section."

**Tool Metadata:**
- AIFunctionFactory enriches tool descriptions with ForEntityTypes metadata
- Example: "Retrieves content documents. [Suitable for entity types: document, documentType]"
- Helps LLM choose appropriate tools based on entity type

**Backend Tool Filtering Removed:**
- Backend tools are NO LONGER filtered by context (cross-context by design)
- LLM uses runtime context (section, entity) + tool metadata to make informed decisions
- Frontend tools STILL filtered (operate on currently open entity)

**How it works:**
1. Runtime context injects section + entity info via system messages
2. Tool descriptions include ForEntityTypes metadata
3. Backend tools always available (LLM decides based on context + metadata)
4. Frontend tools filtered to current entity type only

* **agent:** API endpoint changed from /agents/scopes to /agents/surfaces.
Database column ScopeIds renamed to SurfaceIds (migration required).


### build

* **agent:** Regenerate API clients and build outputs ([7e1b29d](https://github.com/umbraco/Umbraco.AI/commit/7e1b29d4b3087ef493085d7b91e8400a9b2299fe))

### feat

* **agent,agent-ui:** Add agent attribution to chat messages ([6a55d65](https://github.com/umbraco/Umbraco.AI/commit/6a55d652dce5088f5b54f14ee188149ecea16d0a))
* **agent,copilot:** Add surface context contributor and frontend integration ([017aca1](https://github.com/umbraco/Umbraco.AI/commit/017aca1cb889a068035a771cd765360e03ed33e3))
* **agent,core:** Register surface context contributor at startup level ([ef7a576](https://github.com/umbraco/Umbraco.AI/commit/ef7a5769f465d479a0de241f29a431a14b8aefc4))
* **agent:** Add agent execution notifications ([edb6edb](https://github.com/umbraco/Umbraco.AI/commit/edb6edb2248018df86a505f5162e7603fd2d8467))
* **agent:** Add AIAgent lifecycle notifications and service integration ([c53327c](https://github.com/umbraco/Umbraco.AI/commit/c53327cc77062f891411a4d0e763e5fe67ff2e35))
* **agent:** Add auto mode with agent selection to RunAgentController ([3e02b0f](https://github.com/umbraco/Umbraco.AI/commit/3e02b0fada4a88e36941436c3594e9cd29381c9d))
* **agent:** Add context scope API models and migrations (Phase 2 - Part 2) ([b965af4](https://github.com/umbraco/Umbraco.AI/commit/b965af48cf2c0e79ac0f9876f46e883cd7d34258))
* **agent:** Add context scope domain models (Phase 2 - Part 1) ([cdeb5b0](https://github.com/umbraco/Umbraco.AI/commit/cdeb5b05cf1980b88bfee3ac186265554b301109))
* **agent:** Add context scope rule editor UI ([e058d85](https://github.com/umbraco/Umbraco.AI/commit/e058d859a54be9365e54e8a090108fc73d31987d))
* **agent:** Add context-aware agent filtering with scope validation ([9b8d0a9](https://github.com/umbraco/Umbraco.AI/commit/9b8d0a9124734ff85a1196cf8eaf7e426e1a93d0))
* **agent:** Add onCustomEvent callback to transport layer ([f76b586](https://github.com/umbraco/Umbraco.AI/commit/f76b586e699ceab5e9c01f8003904f4ee0292287))
* **agent:** Add scope-aware dimension filtering ([3149f7a](https://github.com/umbraco/Umbraco.AI/commit/3149f7af06434051c36dcfc2ca2816df220d2dfe))
* **agent:** Add section and entity type tag inputs for scope rules ([bdd0b34](https://github.com/umbraco/Umbraco.AI/commit/bdd0b3473067c32db560b241593d4180f94dc943))
* **agent:** Add SelectAgentForPromptAsync method ([e1ad397](https://github.com/umbraco/Umbraco.AI/commit/e1ad39710919139f0f2180ee7149bef87248b5ad))
* **agent:** Create dedicated Availability workspace view ([29ceb8e](https://github.com/umbraco/Umbraco.AI/commit/29ceb8e8206f573908cc35dadee2b1c867aecdf2))
* **agent:** Hide empty tool scopes in agent workspace and user group permissions ([f11c453](https://github.com/umbraco/Umbraco.AI/commit/f11c4538da5c16989db677cc0e3bd6c597eab76d))
* **core,agent:** Add runtime context-based tool filtering to agent factory ([8f8c5ef](https://github.com/umbraco/Umbraco.AI/commit/8f8c5ef0bb7cd925f4ae9202e890771323296138))
* **core,agent:** Add section context and tool metadata to LLM ([c56e727](https://github.com/umbraco/Umbraco.AI/commit/c56e727fa0113540ef32c9cdab5c591f548605b2))
* **core,prompt,agent:** Add persistent menu highlighting for entity containers ([dd9cf3a](https://github.com/umbraco/Umbraco.AI/commit/dd9cf3a6aac91278a8003befc5c7719e4c0e7fd9))

### fix

* **agent:** Add missing Scope property configuration to DbContext ([f550079](https://github.com/umbraco/Umbraco.AI/commit/f5500792e5c30a15e040b83ec46f4e0336cb995e))
* **agent:** Fix build errors in auto mode implementation ([432ef45](https://github.com/umbraco/Umbraco.AI/commit/432ef45ed7f67501e91a82b1762c8cdfb48e25df))
* **agent:** Fixed wrong @umbraco-ai/core peer dependency ([f0e75cc](https://github.com/umbraco/Umbraco.AI/commit/f0e75cc00ecd83b64fd01163f8d8625208c24b24))
* **agent:** Generate CallId when provider returns empty string ([8edbf6f](https://github.com/umbraco/Umbraco.AI/commit/8edbf6f90e3ecb1a76ecc05115d82d0c0ad52956))
* **agent:** Regenerate migrations with proper Designer files ([0815e64](https://github.com/umbraco/Umbraco.AI/commit/0815e6400262a54a1ce0b9e87cc6435080690734))
* **agent:** Register AIAgentScopeValidator in DI container ([04aa65f](https://github.com/umbraco/Umbraco.AI/commit/04aa65f810514f3de19eba1929ef93b94187fc5c))
* **agent:** Update remaining Surface and Scope references ([06ee82d](https://github.com/umbraco/Umbraco.AI/commit/06ee82da46d2ceb3fe95bb9a507d52f0fd998aa1))
* **agent:** Update section tags input to use localization ([976cb7d](https://github.com/umbraco/Umbraco.AI/commit/976cb7d7b003ad33de05d027aaf3e06a87e6fa25))
* **core,agent,prompt,copilot:** Add client ready promises to prevent race conditions ([8b961db](https://github.com/umbraco/Umbraco.AI/commit/8b961dbf5c0c8e74198772c6ff44e570238e7c1d))
* **core,agent,prompt:** Migrate authorization to custom AI section ([c5b4503](https://github.com/umbraco/Umbraco.AI/commit/c5b4503031fa5612f636409cc876659e4632fe82))
* **core,agent:** Only filter context-bound tools (those with ForEntityTypes) ([8322ad0](https://github.com/umbraco/Umbraco.AI/commit/8322ad0f3e27a93b91ca295c3cc774f0694fc252))
* **core,prompt,agent:** Use IEventAggregator instead of INotificationPublisher for Umbraco v17 ([0385280](https://github.com/umbraco/Umbraco.AI/commit/03852809bb696a4eaeaf8150f3e30deb6f9377bb))

### perf

* **agent:** Use Stopwatch for accurate duration measurement in notifications ([0d93829](https://github.com/umbraco/Umbraco.AI/commit/0d938293ddf3d160cef46ef626f4520de894ec53))

### refactor

* **agent,copilot:** Rename context dimensions to scope dimensions ([a888be0](https://github.com/umbraco/Umbraco.AI/commit/a888be09565460ad1b41f3ace9fce3f696e9c948))
* **agent:** Extract surface from context instead of hardcoding ([f8bc70b](https://github.com/umbraco/Umbraco.AI/commit/f8bc70bc026640251fb21406d1afe4d16fdc2c67))
* **agent:** Refactor scope rule editor to use container pattern ([59bdb38](https://github.com/umbraco/Umbraco.AI/commit/59bdb386619585e2fb2e77d15ed41e7856c26a05))
* **agent:** Remove remaining "context" references from agent scope ([6943350](https://github.com/umbraco/Umbraco.AI/commit/6943350322fa256c1b200af8638f46f05d0a1aa1))
* **agent:** Remove WorkspaceAliases from agent scope rules ([4350f55](https://github.com/umbraco/Umbraco.AI/commit/4350f5515984beb85f650f043d1be8ddf0e660cc))
* **agent:** Rename agent availability scope (ContextScope → Scope) ([227893e](https://github.com/umbraco/Umbraco.AI/commit/227893ed52647e610ad860295910d293b61018d2))
* **agent:** Rename agent categorization Scope → Surface ([4709705](https://github.com/umbraco/Umbraco.AI/commit/470970592e3b2ac6c3a412a93451e492b210a812))
* **agent:** Rename EntityTypeAlias to EntityType in context ([ae094db](https://github.com/umbraco/Umbraco.AI/commit/ae094db8a27a7554f5af02ee082f8346863a3cea))
* **agent:** Rename EntityTypeAliases to EntityTypes ([6566ac7](https://github.com/umbraco/Umbraco.AI/commit/6566ac7c94843cf996f176aaacfe9e61d4b5f09f))
* **agent:** Rename scope rule files and folder for consistency ([d52e180](https://github.com/umbraco/Umbraco.AI/commit/d52e1805775ab73243adc40cdcb6b30844e9b1a7))
* **agent:** Simplify agent execution notification implementation ([bafb2ca](https://github.com/umbraco/Umbraco.AI/commit/bafb2ca68751076374f324462bb1c5652cb29665))
* **agent:** Update frontend for Surface terminology ([79dabb9](https://github.com/umbraco/Umbraco.AI/commit/79dabb93b439d53195f8496926718bd9c6d71cb7))
* **agent:** Use runtime context infrastructure for context extraction ([1474d1a](https://github.com/umbraco/Umbraco.AI/commit/1474d1a48c165bcd366e691b6f485e5481eca1e0))
* **core,agent,copilot:** Rename SectionAlias to Section ([353e167](https://github.com/umbraco/Umbraco.AI/commit/353e1670fdcdc09f88c9055d81d7b688b693bccc))
* **prompt,agent:** Rename scope rule components for consistency ([9115f0e](https://github.com/umbraco/Umbraco.AI/commit/9115f0eebc35cf06611d3792bad921d67038d6fb))
## [1.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.0.0...Umbraco.AI.Agent@1.1.0) (2026-02-10)

### feat

* **agent:** Add database migrations for UserGroupPermissions column ([c1cf3d4](https://github.com/umbraco/Umbraco.AI/commit/c1cf3d4ad31863e889f9964e43c824bd794c0f09))
* **agent:** Add dedicated Permissions workspace view ([96f2481](https://github.com/umbraco/Umbraco.AI/commit/96f2481b16515979fa8a0111382f2d7fe9b84b28))
* **agent:** Add frontend tool repository pattern for cross-package communication ([8de3ab3](https://github.com/umbraco/Umbraco.AI/commit/8de3ab31ca63afa21f1b1cd5ef1c3f0d296a98eb))
* **agent:** Add tool permission columns to persistence layer ([cb7e4ac](https://github.com/umbraco/Umbraco.AI/commit/cb7e4ac1b1e6165d5b57906b44405ae1496836b3))
* **agent:** Add tool permission properties and service methods ([07a112d](https://github.com/umbraco/Umbraco.AI/commit/07a112d08c915781742d99c29f7f95dc4ef573ab))
* **agent:** Add tool permission properties to API models ([a825a03](https://github.com/umbraco/Umbraco.AI/commit/a825a032d689c9634c78bba8e32804857a4b048e))
* **agent:** Add tool permissions override modal and wrapper ([8c0317a](https://github.com/umbraco/Umbraco.AI/commit/8c0317a1ae8cd8b1a7f98f770d3ad9f3ca38f6e5))
* **agent:** Add tool scope picker and permissions UI ([c278119](https://github.com/umbraco/Umbraco.AI/commit/c278119a5c141a658570ab12f8184222667801c4))
* **agent:** Add user group permission overrides data model ([f98f799](https://github.com/umbraco/Umbraco.AI/commit/f98f799ff293561380a9a30dc166599492203b5b))
* **agent:** Add user group permissions to API layer ([bc2fca6](https://github.com/umbraco/Umbraco.AI/commit/bc2fca6519be58765517aabbd46479d63a2edc5d))
* **agent:** Add user group permissions to frontend types ([7fe7eb6](https://github.com/umbraco/Umbraco.AI/commit/7fe7eb6ea59c8a0211555c4aa5b97a81a48137bc))
* **agent:** Add validation to Agent workspace ([e8ca381](https://github.com/umbraco/Umbraco.AI/commit/e8ca3818ec7ea922a99e5d6b5bef1ac8641e605e))
* **agent:** Auto-cleanup orphaned user group overrides ([ed9eda5](https://github.com/umbraco/Umbraco.AI/commit/ed9eda5ec348f8c983276c3551ceaf5b5af194f4))
* **agent:** Implement tool picker for allowed tools ([ab7d043](https://github.com/umbraco/Umbraco.AI/commit/ab7d0435a829893c2044f1a1c665d3a2043742df))
* **agent:** Implement user group permission resolution ([41b891f](https://github.com/umbraco/Umbraco.AI/commit/41b891fa1a46e4f7a39bca47ddd7e83b99c92507))
* **agent:** Integrate tool permissions in agent factory and API ([58756f7](https://github.com/umbraco/Umbraco.AI/commit/58756f72498d6426139e6b2e7891e794cad77ac8))
* **agent:** Integrate user group tool permissions into permissions view ([0b89931](https://github.com/umbraco/Umbraco.AI/commit/0b899314546f424aac7ae3cf2d71831d743166e3))
* **agent:** Make UaiAgentRepository active with observable state ([13bc53f](https://github.com/umbraco/Umbraco.AI/commit/13bc53f89f5e09882a3d6fa4e9088b7b9b5a1a1a))
* **agent:** Refactor tool scope picker to toggle-based permissions UI ([e549242](https://github.com/umbraco/Umbraco.AI/commit/e54924225b32fd0e990350d616d0a05986ca0002))
* **core,agent,copilot:** Add tool metadata flow for scope and destructive permissions ([6e9efbc](https://github.com/umbraco/Umbraco.AI/commit/6e9efbc5cd01b4fb79ec3731a47e4ca64b05efb7))
* **core,agent,prompt:** Add alias existence API endpoints ([f48d7e9](https://github.com/umbraco/Umbraco.AI/commit/f48d7e9eb8218fee27adbb8bec00ed74c0c897ff))
* **core,agent,prompt:** Add visual error indicators for duplicate alias validation ([cdc56f0](https://github.com/umbraco/Umbraco.AI/commit/cdc56f0ea9f394a6acbbe7e8f43cd12bfbee4a65))
* **prompt,agent:** Add required validation to instructions fields ([c4716d2](https://github.com/umbraco/Umbraco.AI/commit/c4716d234900fdca6088447e7b9b2bc5ee16c6c6))

### fix

* **agent, prompt, openai:** fix validation states for required backoffice fields (#33) ([4c31e25](https://github.com/umbraco/Umbraco.AI/commit/4c31e255a68aa281787feb760d172586599cff3c)), closes [#33](https://github.com/umbraco/Umbraco.AI/issues/33)
* **agent:** Add missing AllowedToolIds and AllowedToolScopeIds to AgentItemResponseModel ([6114b07](https://github.com/umbraco/Umbraco.AI/commit/6114b070b93276ce061ea7e2e38d23a155198c3f))
* **agent:** Add missing migration designer files ([12dce0d](https://github.com/umbraco/Umbraco.AI/commit/12dce0de977bd46fcf8a7aaac11ae307a1e514db))
* **agent:** Add type assertions for userGroupPermissions ([ebbfeb8](https://github.com/umbraco/Umbraco.AI/commit/ebbfeb8d136bf23baed7b9d6ff7a28b7da77aac6))
* **agent:** Fix TypeScript compilation errors ([b508f63](https://github.com/umbraco/Umbraco.AI/commit/b508f6336cbb69a8bab3f8233a9df60447e71aa4))
* **agent:** Fix TypeScript compilation errors in repository ([5bd7c79](https://github.com/umbraco/Umbraco.AI/commit/5bd7c796fd53bb938e4384a35ed6a03c0636b2e3))
* **agent:** Fixed agent package being too liberal with the umbraco-marketplace tag ([4b3b3df](https://github.com/umbraco/Umbraco.AI/commit/4b3b3dfe29258b56dc5c19853e46290adc19b11c))
* **agent:** Fixed wrong localization string for agent bulk delete ([440fc28](https://github.com/umbraco/Umbraco.AI/commit/440fc2809923824ad495fff9e57d8e30e34a8c0d))
* **agent:** Remove translation scope from migration defaults ([ab05f8f](https://github.com/umbraco/Umbraco.AI/commit/ab05f8fabac4e42c62767e9991fcd0124291119f))
* **agent:** Resolve circular dependency in AIAgentFactory ([cf41854](https://github.com/umbraco/Umbraco.AI/commit/cf418540bfd361e95db5304ae8c657ae402c4f00))
* **agent:** Update tool-scope-picker to use AgentsService and correct types ([77e1bd4](https://github.com/umbraco/Umbraco.AI/commit/77e1bd4a18629d9c8b1fad8ab1ea74a80a3de4a7))
* **core,agent,prompt:** Add checkValidity() to trigger visual validation state ([b1dc012](https://github.com/umbraco/Umbraco.AI/commit/b1dc0129791129e28becc7b8ff9165d72e628000))
* **core,agent,prompt:** Escape hyphen in regex pattern ([49092af](https://github.com/umbraco/Umbraco.AI/commit/49092afef2ce95239bbc33cd748df9d5fdb37fbd))
* **core,agent,prompt:** Fix validation blocking by calling checkValidity() method ([1766901](https://github.com/umbraco/Umbraco.AI/commit/1766901e5e308235aed721bdbfc90d84e3c07fd5))
* **core,agent,prompt:** Fix validation issues from code review ([5984276](https://github.com/umbraco/Umbraco.AI/commit/5984276e463b7dccd625edf1181c4c950b6555a7))
* **core,agent,prompt:** Properly block save on duplicate alias via validation messages ([908d1c8](https://github.com/umbraco/Umbraco.AI/commit/908d1c8592755e08a88e92ef0e246b0783479da5))
* **core,agent,prompt:** Use setCustomValidity for visual error display ([346f0e8](https://github.com/umbraco/Umbraco.AI/commit/346f0e8ad04776c0b39c67d39695ce00962c7520))
* **core,agent:** Fix breaking unit tests ([14f9c47](https://github.com/umbraco/Umbraco.AI/commit/14f9c4705fa50065501df3c4b88357db185d2858))

### perf

* **agent:** Fetch single agent instead of all agents on update ([8fe5817](https://github.com/umbraco/Umbraco.AI/commit/8fe5817e86f48e00047eaa59e77dafed5e92fb14))

### refactor

* **agent,prompt:** Standardize alias pattern to lowercase only ([297513c](https://github.com/umbraco/Umbraco.AI/commit/297513c66d05cbf2516950086a281a8c7dac35cc))
* **agent:** Change tool scope picker to single column layout ([8f30edd](https://github.com/umbraco/Umbraco.AI/commit/8f30eddd91cbaaebcc5ad910b166868112c6c7b6))
* **agent:** Extract tool resolution logic to helper class ([61853c2](https://github.com/umbraco/Umbraco.AI/commit/61853c2be87e415d56d9c3e9aea782be43e21152))
* **agent:** Rename "Enabled" to "Allowed" for tool permissions ([3ee314c](https://github.com/umbraco/Umbraco.AI/commit/3ee314c03aef2a5bfe74bcdb4bcf7c59bc821bc2))
* **agent:** Rename scope-picker to agent-scope-picker ([a80bcf1](https://github.com/umbraco/Umbraco.AI/commit/a80bcf1a0d9bdadb250b02223681fcd0e3579e23))
* **agent:** Rename tool scope picker to permissions component ([a36a4a6](https://github.com/umbraco/Umbraco.AI/commit/a36a4a6155ebd58a2854f3804278a133831eb3f3))
* **agent:** Simplify tool permission metadata flow ([a0cf730](https://github.com/umbraco/Umbraco.AI/commit/a0cf730d79f702d75724b704d1a3517a4a259db2))
* **agent:** Use createExtensionApiByAlias for repository instantiation ([a895d84](https://github.com/umbraco/Umbraco.AI/commit/a895d84f115639068bace8ede099057f16b4b9f9))

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@1.0.0...Umbraco.AI.Agent@1.0.1) (2026-02-04)

### Bug Fixes

* **agent:** Fixed agent package being too liberal with the umbraco-marketplace tag ([4b3b3df](https://github.com/umbraco/Umbraco.AI/commit/4b3b3dfe29258b56dc5c19853e46290adc19b11c))

## [1.0.0] - 2026-02-03

Initial release.

[1.0.0]: https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Agent@1.0.0
