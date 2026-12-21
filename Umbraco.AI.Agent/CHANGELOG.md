# Changelog - Umbraco.AI.Agent

All notable changes to Umbraco.AI.Agent will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.6.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.5.1...Umbraco.AI.Agent@17.6.0) (2026-12-21)

### feat

* **agent:** Add agent memory and the personal context switch (v17 port) (#850) ([8597ea0](https://github.com/umbraco/Umbraco.AI/commit/8597ea0ddfa5b1b60d0390eb5919ff77a61238fe)), closes [#850](https://github.com/umbraco/Umbraco.AI/issues/850)
* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#890) ([a0f4a2a](https://github.com/umbraco/Umbraco.AI/commit/a0f4a2a066b334b687f537cd19c01c2a5557969c)), closes [#890](https://github.com/umbraco/Umbraco.AI/issues/890) [#884](https://github.com/umbraco/Umbraco.AI/issues/884)

### fix

* **agent:** Grant frontend tools from user group scope allows (#929) ([e65bd43](https://github.com/umbraco/Umbraco.AI/commit/e65bd432ad49d4969f4cede0cbcef1c9dfac963a)), closes [#929](https://github.com/umbraco/Umbraco.AI/issues/929) [#908](https://github.com/umbraco/Umbraco.AI/issues/908) [#916](https://github.com/umbraco/Umbraco.AI/issues/916)
* **core,search,agent,prompt,conversations:** Start SQLite write scopes with a write (#924) ([69b8b0f](https://github.com/umbraco/Umbraco.AI/commit/69b8b0fb610bbb7533f868f18346b6d8477cbc3a)), closes [#924](https://github.com/umbraco/Umbraco.AI/issues/924) [#901](https://github.com/umbraco/Umbraco.AI/issues/901) [#892](https://github.com/umbraco/Umbraco.AI/issues/892) [#892](https://github.com/umbraco/Umbraco.AI/issues/892)

## [17.5.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.5.0...Umbraco.AI.Agent@17.5.1) (2026-12-14)

### fix

* **core,agent,automate:** Cancelled runs and Run Completed response (v17 port) (#860) ([071fe36](https://github.com/umbraco/Umbraco.AI/commit/071fe3694bea4d21d1fe228d6d19ff5439429fbf)), closes [#860](https://github.com/umbraco/Umbraco.AI/issues/860)

## [17.5.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.4.4...Umbraco.AI.Agent@17.5.0) (2026-12-02)

### feat

* **core,agent,prompt,automate,agent-deploy,prompt-deploy,copilot-workspace:** Granular permissions (#804) ([1eefe3d](https://github.com/umbraco/Umbraco.AI/commit/1eefe3dcbf2ab4a63a9fbab97b1437ba0107cb09)), closes [#804](https://github.com/umbraco/Umbraco.AI/issues/804) [#779](https://github.com/umbraco/Umbraco.AI/issues/779)

### fix

* **agent,agent-ui,copilot-workspace:** Keep denied tool results and parallel approvals intact (#819) ([b18dde5](https://github.com/umbraco/Umbraco.AI/commit/b18dde55a6267796ad9c335ed6f3edb3dddf0e06)), closes [#819](https://github.com/umbraco/Umbraco.AI/issues/819) [#818](https://github.com/umbraco/Umbraco.AI/issues/818)

## [17.4.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.4.3...Umbraco.AI.Agent@17.4.4) (2026-11-17)

### fix

* **core,prompt,agent,conversations,search:** Run database migrations before other packages start ([56914bc](https://github.com/umbraco/Umbraco.AI/commit/56914bc9e93965d450b1046d1b283512ec54cd6d)), closes [#685](https://github.com/umbraco/Umbraco.AI/issues/685)

## [17.4.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.4.2...Umbraco.AI.Agent@17.4.3) (2026-11-11)

### fix

* **agent,agent-ui,core:** Remove a guardrail-blocked answer and keep it out of history ([aac801c](https://github.com/umbraco/Umbraco.AI/commit/aac801cb6c93425dee2c738a55f28d5fba3cc65e)), closes [#712](https://github.com/umbraco/Umbraco.AI/issues/712) [#717](https://github.com/umbraco/Umbraco.AI/issues/717)
* **agent,agent-ui:** Cancel the whole turn with an abort signal ([37ce2e0](https://github.com/umbraco/Umbraco.AI/commit/37ce2e0bc04ae2f292c137e5d90cf41897164396)), closes [#692](https://github.com/umbraco/Umbraco.AI/issues/692)
* **agent,agent-ui:** Stop the run when Cancel is pressed ([8fd8252](https://github.com/umbraco/Umbraco.AI/commit/8fd8252592a00305b17a5731e93df578de89dce6)), closes [#692](https://github.com/umbraco/Umbraco.AI/issues/692)

## [17.4.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.4.1...Umbraco.AI.Agent@17.4.2) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 17.7.0.

## [17.4.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.4.0...Umbraco.AI.Agent@17.4.1) (2026-10-26)

### fix

* **agent:** Apply user group denies to front-end tools ([db74442](https://github.com/umbraco/Umbraco.AI/commit/db7444252955b2a2f3670c2ab768547dffa927a1))

## [17.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.3.0...Umbraco.AI.Agent@17.4.0) (2026-10-19)

### feat

* **agent,agent-deploy:** Add starter prompts to the agent definition ([e9efef8](https://github.com/umbraco/Umbraco.AI/commit/e9efef8e15eeb1abb8e58a4644cf6b269016130b))
* **agent:** Route auto mode with Decision through a pluggable agent selector ([c40af68](https://github.com/umbraco/Umbraco.AI/commit/c40af6828f74c31ce93f9611658d3ed003ad35cf)), closes [#463](https://github.com/umbraco/Umbraco.AI/issues/463)
* **agent:** Suggest starter prompts from an agent's instructions ([3bfaef4](https://github.com/umbraco/Umbraco.AI/commit/3bfaef4b17421fd3cb9d6707c8242d8a4bc5cec9))
* **core,prompt,agent:** Let packages create items with a known Id ([74501bf](https://github.com/umbraco/Umbraco.AI/commit/74501bfd12e954960fd9398a758ea2f48603e647)), closes [#545](https://github.com/umbraco/Umbraco.AI/issues/545) [#544](https://github.com/umbraco/Umbraco.AI/issues/544)
* **core,typesafe,deploy,automate,agent:** Add experimental Decision capability ([6c338c2](https://github.com/umbraco/Umbraco.AI/commit/6c338c247273031ba7677db632729d2789fc0157)), closes [#419](https://github.com/umbraco/Umbraco.AI/issues/419)

### fix

* **core,agent,copilot-workspace:** Show the real reason when an AI management request fails ([91aeaa6](https://github.com/umbraco/Umbraco.AI/commit/91aeaa679d3aa7c3c99021b02d87e3d29f44b3b2))
* **core,agent,prompt:** Count agent and prompt runs, not every AI call in them ([56d45ca](https://github.com/umbraco/Umbraco.AI/commit/56d45ca360aaa569e4c4ff86621c5a7e6aa9635e)), closes [#564](https://github.com/umbraco/Umbraco.AI/issues/564)
* **core,agent:** Keep each AI call's runtime context to its own async flow ([317c487](https://github.com/umbraco/Umbraco.AI/commit/317c487506f14abfa29666c4d19277e9d8246104))

## [17.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.2.0...Umbraco.AI.Agent@17.3.0) (2026-10-05)

### feat

* **agent-ui,agent:** Send the previous auto pick with each run ([710934c](https://github.com/umbraco/Umbraco.AI/commit/710934c46a8a0d167ad348caa921348001c75b4b))
* **agent:** Add agent selector types and collection builder ([83afdc2](https://github.com/umbraco/Umbraco.AI/commit/83afdc257460d486a899c6029861400f66219135))
* **agent:** Add AIAgentSelectedNotification ([a719f9b](https://github.com/umbraco/Umbraco.AI/commit/a719f9b9bd553918de687ece1e3ef87d5f384ce7))
* **agent:** Add LLMAgentSelector ([e1ec351](https://github.com/umbraco/Umbraco.AI/commit/e1ec35140d47b16c31334cb0dea038e6b877e8a0))
* **agent:** Add opt-in StickyAgentSelector ([27e03e8](https://github.com/umbraco/Umbraco.AI/commit/27e03e845e84fe949e4ce2686b7de235e2ae2f01))
* **agent:** Add the agent selection service ([6a74137](https://github.com/umbraco/Umbraco.AI/commit/6a74137c380602e45eb68ea878094ea0a88f8a10))
* **agent:** Publish AIAgentSelectedNotification and add AIAgentSelectorIds ([b297821](https://github.com/umbraco/Umbraco.AI/commit/b297821cb543399ddac60d01403619fb0e50bfd1))
* **agent:** Record the auto selector and reason in agent run audit metadata ([8fdede1](https://github.com/umbraco/Umbraco.AI/commit/8fdede1f74ab2bcfff4e3d572eacea0eb9f52649))
* **agent:** Register LLMAgentSelector and proxy SelectAgentForPromptAsync ([982197f](https://github.com/umbraco/Umbraco.AI/commit/982197f1305a023d258190e8ca6eab00a606f1b2))
* **agent:** Route auto agent selection through IAIAgentSelectionService ([4839f3a](https://github.com/umbraco/Umbraco.AI/commit/4839f3aadd86e1a944a2c180cddc16be729c3a30))
* **core,agent:** Add tool executing and executed notifications ([772daf0](https://github.com/umbraco/Umbraco.AI/commit/772daf016f8365dc2149592b46c44bf397b35957))

### fix

* **agent,copilot-workspace:** Require surface opt-in for explicitly named agents ([39bdc71](https://github.com/umbraco/Umbraco.AI/commit/39bdc715dded343fee2b575680ca262491e4a849))
* **agent:** Report failed AG-UI runs as failed in the executed notification ([aee2ba8](https://github.com/umbraco/Umbraco.AI/commit/aee2ba845422f5ad009adbe8fbddf2bd982e7fa5))
* **agent:** Skip a selector that times out instead of failing auto selection ([29c4693](https://github.com/umbraco/Umbraco.AI/commit/29c4693bb4293d93e1d96996bebdb4b0af398782))

## [17.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.2.0-rc.4...Umbraco.AI.Agent@17.2.0) (2026-10-01)

### feat

* **agent,automate:** Let Run Agent steps make changes that don't need approval ([90dd4c1](https://github.com/umbraco/Umbraco.AI/commit/90dd4c132ffe4b5306c4f24acff05e6f64b7c78c))
* **core,agent:** Only interrupt the editor for actions they can't undo themselves ([2013142](https://github.com/umbraco/Umbraco.AI/commit/2013142d2b471f42e56270fe71d7033e300263fd))

### fix

* **agent,core:** Make client-ready dual-reachable to fix hanging agent-load promise ([5107b19](https://github.com/umbraco/Umbraco.AI/commit/5107b19a97329a0d49e0828685fddfd63cf1d477))
* **agent,frontend:** Show text instead of raw keys in agent delete prompts and labels ([a48e1e1](https://github.com/umbraco/Umbraco.AI/commit/a48e1e174dcea17f4802072b812d0d099b4854b3))
* **agent:** Clear stale "Calling <tool>..." status once its result arrives ([e92ab1b](https://github.com/umbraco/Umbraco.AI/commit/e92ab1b0d3b012564c70013a40c92ff6ecc39c71)), closes [#376](https://github.com/umbraco/Umbraco.AI/issues/376)
* **agent:** Fall back to surface id when no localization key exists ([965dda4](https://github.com/umbraco/Umbraco.AI/commit/965dda4b208af610c84710db4c883443a8616f34)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **agent:** Keep multiple tool calls when no tool needs approval ([2d4aa3c](https://github.com/umbraco/Umbraco.AI/commit/2d4aa3c9956c22d6f40fe6f9b0789ac9672be223))
* **agent:** Never leave a dangling tool_use behind an aborted or cancelled tool call ([1cb1dc1](https://github.com/umbraco/Umbraco.AI/commit/1cb1dc16524a1981ae882b683deabb5a72df59ae)), closes [#381](https://github.com/umbraco/Umbraco.AI/issues/381)
* **agent:** Populate runtime context asynchronously on the Copilot chat path ([40c12ae](https://github.com/umbraco/Umbraco.AI/commit/40c12ae801d5e5909dd7d3b0cc407d5e380cf4ce))
* **agent:** Preserve GuardrailIds, Scope and AgentType on version rollback ([c80760c](https://github.com/umbraco/Umbraco.AI/commit/c80760c6de9d68168499145a1196875c84cf01a8)), closes [#405](https://github.com/umbraco/Umbraco.AI/issues/405)
* **agent:** Report a clear error when a run hits the output token limit ([cc9fa83](https://github.com/umbraco/Umbraco.AI/commit/cc9fa838c1dbb973185f76c441e47d518d401bf0)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)
* **agent:** Stop the agent picker looking up the empty GUID ([ce99348](https://github.com/umbraco/Umbraco.AI/commit/ce993488252301367e4a4e8bd1298a1a638aa689))
* **agent:** Tell the model the user declined a denied tool call ([a1220a5](https://github.com/umbraco/Umbraco.AI/commit/a1220a53563e531f7b63bef6af5a3ad2e04baeab))
* **agent:** Tell the user which guardrail blocked a reply instead of a generic error ([7bb0484](https://github.com/umbraco/Umbraco.AI/commit/7bb0484ab586f3dda7c7cbdbc5be5c244ed03736))
* **core,agent,copilot:** Add missing tool and surface translations ([c8e4de1](https://github.com/umbraco/Umbraco.AI/commit/c8e4de1b9abf4a1277f488f263798155349a5446)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core,agent:** Turn on throwOnError so a failed request always shows a notification ([f298972](https://github.com/umbraco/Umbraco.AI/commit/f29897201dd618604d709beaf73cb00bfbceba60))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([1030097](https://github.com/umbraco/Umbraco.AI/commit/10300979802a28f8da0f648035162b7854323f53))

### refactor

* **copilot-workspace,agent:** Simplify the restored-message mapper ([3ca894d](https://github.com/umbraco/Umbraco.AI/commit/3ca894df44cd810a72df146be9f8a21ad448376e))
* **core,agent:** Replace async runtime-context plumbing with a sync file-extraction path ([a7fc182](https://github.com/umbraco/Umbraco.AI/commit/a7fc1827665db9b78f5747fdd87eaafe98ef1a17))

## [17.2.0-rc.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.2.0-rc.3...Umbraco.AI.Agent@17.2.0-rc.4) (2026-09-16)

### fix

* **agent,anthropic:** Stop the volatile runtime context from poisoning the cached prompt prefix ([a3d37fc](https://github.com/umbraco/Umbraco.AI/commit/a3d37fc877e36d34c2d99dd1d0cd4941acac866b))
* **agent,copilot-workspace:** Load persisted session state before other scoped DB work ([9f0f457](https://github.com/umbraco/Umbraco.AI/commit/9f0f4570ddea48c352de52143d333218e1858e69)), closes [umbraco/Umbraco.AI#375](https://github.com/umbraco/Umbraco.AI/issues/375)
* **agent,copilot-workspace:** Stop duplicate/stale conversation history on reconnect ([96ac859](https://github.com/umbraco/Umbraco.AI/commit/96ac8590b6cf394dadeb774c54f0d8d53c2cac5d)), closes [umbraco/Umbraco.AI#375](https://github.com/umbraco/Umbraco.AI/issues/375)
* **agent,copilot:** Stop a restored/aborted thread ever holding a dangling tool_use ([a0c5ee6](https://github.com/umbraco/Umbraco.AI/commit/a0c5ee67878c9b7e5f8ba5009e7eb6c0f840de43)), closes [#381](https://github.com/umbraco/Umbraco.AI/issues/381)
* **agent:** Clear stale "Calling <tool>..." status once its result arrives ([dc50908](https://github.com/umbraco/Umbraco.AI/commit/dc509082fdc4123fc657a3806b78db8ee9dada4f)), closes [#376](https://github.com/umbraco/Umbraco.AI/issues/376)

## [17.2.0-rc.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.2.0-rc.2...Umbraco.AI.Agent@17.2.0-rc.3) (2026-09-09)

### fix

* **agent:** Bind persisted agent runs to their session so history persists ([b4b282b](https://github.com/umbraco/Umbraco.AI/commit/b4b282b56df5b573553a6bb168fe9ee4a5598266))
* **agent:** Catch a failed chat-attachment fetch instead of an unhandled rejection ([fa71be5](https://github.com/umbraco/Umbraco.AI/commit/fa71be5a6200b401d9f9a342fb28d0fa7496e8ab))
* **agent:** Resolve dangling approvals and unsafe session-save in persisted runs ([563ecb9](https://github.com/umbraco/Umbraco.AI/commit/563ecb944ceded50b6e29bbcd6de2942233eb28d))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([16731d5](https://github.com/umbraco/Umbraco.AI/commit/16731d503e14e622c923fafe913e050863e541d1))

### refactor

* **agent:** Share the dangling-approval-denial logic between AG-UI and persisted paths ([361cb02](https://github.com/umbraco/Umbraco.AI/commit/361cb02abd39d577e273c19299e393288b1486e5))

## [17.2.0-rc.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.2.0-rc.1...Umbraco.AI.Agent@17.2.0-rc.2) (2026-08-22)

### fix

* **agent,copilot-workspace:** Auto-deny an approval left dangling by a reload ([5f91fb9](https://github.com/umbraco/Umbraco.AI/commit/5f91fb9fa7a55e6942a56ffa798019bd7d1fabb7))
* **agent:** Fix stale DescribeInvocation cref left over from the async rename ([0027604](https://github.com/umbraco/Umbraco.AI/commit/002760464c19d9beec7d70beae323a73e58745f2))

## [17.2.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.1.4...Umbraco.AI.Agent@17.2.0-rc.1) (2026-08-18)

### feat

* **agent,copilot:** Lock destructive backend tools out of the contextual copilot surface ([6e4854b](https://github.com/umbraco/Umbraco.AI/commit/6e4854b5484768bddb9f88b8dd8eab0d1dd3fdfc))

### fix

* **agent,conversations:** Lead every agent request with the runtime-context system message ([b262204](https://github.com/umbraco/Umbraco.AI/commit/b2622049e08d6b332d227809794995e13c8887b0))
* **agent,copilot-workspace:** Stop double-storing attachment bytes in conversation history ([ff8106c](https://github.com/umbraco/Umbraco.AI/commit/ff8106c950eb83064d2029f7a8f47a77068fd576))
* **agent,copilot-workspace:** Stop the file retention sweep aging out live persisted conversations ([01757fe](https://github.com/umbraco/Umbraco.AI/commit/01757feb51b307b61c7970096fd83eeac9133e9a))
* **agent:** Cache a confirmed-alive thread so the sweep stops re-asking every hour ([7f227bf](https://github.com/umbraco/Umbraco.AI/commit/7f227bf81f50a415f569be8cfc3750d55209b225))
* **agent:** Keep filenames and remote links when converting back to AG-UI ([58306cf](https://github.com/umbraco/Umbraco.AI/commit/58306cf81ee16cd143387bd3ebb26fc95b99eddc))
* **agent:** Resolve tool permissions once per agent execution ([13acd95](https://github.com/umbraco/Umbraco.AI/commit/13acd958463ca446511bc44e5ace439b94b3e9e9))
* **agent:** Restore controller activation for the AG-UI stream endpoint ([9c80d65](https://github.com/umbraco/Umbraco.AI/commit/9c80d65a9788fd92d6facfdb4e75f56b598c5af9))
* **core,agent,agent-ui,copilot,copilot-workspace,ci:** Stop leaking internal components into the shared entry file (#328) ([0431da5](https://github.com/umbraco/Umbraco.AI/commit/0431da59443dfcf2ebbadf3d59f9d1709bcd2177)), closes [#328](https://github.com/umbraco/Umbraco.AI/issues/328) [#324](https://github.com/umbraco/Umbraco.AI/issues/324) [#324](https://github.com/umbraco/Umbraco.AI/issues/324)
* **core,agent:** Pass the real filename to file processing handlers ([85a9292](https://github.com/umbraco/Umbraco.AI/commit/85a92927c6f44bfb2182b6fed00fe464c2adeb28)), closes [#304](https://github.com/umbraco/Umbraco.AI/issues/304)
* **core,agent:** Suppress execution-context flow for recurring hosted services ([680fc53](https://github.com/umbraco/Umbraco.AI/commit/680fc53e945113cb9e0e6acdea59dad6c66ff7d4)), closes [#22331](https://github.com/umbraco/Umbraco.AI/issues/22331)

## [17.1.7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.1.6...Umbraco.AI.Agent@17.1.7) (2026-09-24)

### fix

* **agent:** Clear stale "Calling <tool>..." status once its result arrives ([e92ab1b](https://github.com/umbraco/Umbraco.AI/commit/e92ab1b0d3b012564c70013a40c92ff6ecc39c71)), closes [#376](https://github.com/umbraco/Umbraco.AI/issues/376)
* **agent:** Fall back to surface id when no localization key exists ([965dda4](https://github.com/umbraco/Umbraco.AI/commit/965dda4b208af610c84710db4c883443a8616f34)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **agent:** Never leave a dangling tool_use behind an aborted or cancelled tool call ([1cb1dc1](https://github.com/umbraco/Umbraco.AI/commit/1cb1dc16524a1981ae882b683deabb5a72df59ae)), closes [#381](https://github.com/umbraco/Umbraco.AI/issues/381)
* **agent:** Preserve GuardrailIds, Scope and AgentType on version rollback ([c80760c](https://github.com/umbraco/Umbraco.AI/commit/c80760c6de9d68168499145a1196875c84cf01a8)), closes [#405](https://github.com/umbraco/Umbraco.AI/issues/405)
* **agent:** Report a clear error when a run hits the output token limit ([cc9fa83](https://github.com/umbraco/Umbraco.AI/commit/cc9fa838c1dbb973185f76c441e47d518d401bf0)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)
* **core,agent,copilot:** Add missing tool and surface translations ([c8e4de1](https://github.com/umbraco/Umbraco.AI/commit/c8e4de1b9abf4a1277f488f263798155349a5446)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)

## [17.1.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.1.4...Umbraco.AI.Agent@17.1.6) (2026-09-10)

### fix

* **agent,core:** Make client-ready dual-reachable to fix hanging agent-load promise ([5107b19](https://github.com/umbraco/Umbraco.AI/commit/5107b19a97329a0d49e0828685fddfd63cf1d477))
* **agent:** Populate runtime context asynchronously on the Copilot chat path ([40c12ae](https://github.com/umbraco/Umbraco.AI/commit/40c12ae801d5e5909dd7d3b0cc407d5e380cf4ce))
* **core,agent:** Turn on throwOnError so a failed request always shows a notification ([f298972](https://github.com/umbraco/Umbraco.AI/commit/f29897201dd618604d709beaf73cb00bfbceba60))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([1030097](https://github.com/umbraco/Umbraco.AI/commit/10300979802a28f8da0f648035162b7854323f53))

## [17.1.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.1.3...Umbraco.AI.Agent@17.1.4) (2026-08-17)

### feat

* **agent:** Serve conversation files through the authenticated API ([c974f4b](https://github.com/umbraco/Umbraco.AI/commit/c974f4bd9a59294ec41800a3c98afec2e0255939))

### fix

* **agent:** Fall back to the plain URL for non-stored images ([e7faffd](https://github.com/umbraco/Umbraco.AI/commit/e7faffd9e9079a7c59c68bf3fa3631aad5570c9a))
* **agent:** Store conversation uploads outside the web root ([d35b6af](https://github.com/umbraco/Umbraco.AI/commit/d35b6af5c70372f33dfc105f3aaf6f8eafeb731a))
* **core,agent,prompt,copilot:** Stop leaking internal components into the shared entry file (#326) ([41f3d61](https://github.com/umbraco/Umbraco.AI/commit/41f3d61d6915bbfcaa461b8cd57e7030fc0a4f0a)), closes [#326](https://github.com/umbraco/Umbraco.AI/issues/326) [#324](https://github.com/umbraco/Umbraco.AI/issues/324)

## [17.1.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.1.1...Umbraco.AI.Agent@17.1.3) (2026-08-11)

### fix

* **agent,conversations:** Lead every agent request with the runtime-context system message ([b262204](https://github.com/umbraco/Umbraco.AI/commit/b2622049e08d6b332d227809794995e13c8887b0))
* **agent:** Keep filenames and remote links when converting back to AG-UI ([58306cf](https://github.com/umbraco/Umbraco.AI/commit/58306cf81ee16cd143387bd3ebb26fc95b99eddc))
* **agent:** Resolve tool permissions once per agent execution ([13acd95](https://github.com/umbraco/Umbraco.AI/commit/13acd958463ca446511bc44e5ace439b94b3e9e9))
* **agent:** Restore controller activation for the AG-UI stream endpoint ([9c80d65](https://github.com/umbraco/Umbraco.AI/commit/9c80d65a9788fd92d6facfdb4e75f56b598c5af9))
* **core,agent:** Pass the real filename to file processing handlers ([85a9292](https://github.com/umbraco/Umbraco.AI/commit/85a92927c6f44bfb2182b6fed00fe464c2adeb28)), closes [#304](https://github.com/umbraco/Umbraco.AI/issues/304)
* **core,agent:** Suppress execution-context flow for recurring hosted services ([680fc53](https://github.com/umbraco/Umbraco.AI/commit/680fc53e945113cb9e0e6acdea59dad6c66ff7d4)), closes [#22331](https://github.com/umbraco/Umbraco.AI/issues/22331)

## [17.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.1.0...Umbraco.AI.Agent@17.1.1) (2026-07-27)

### fix

* **agent:** Apply profile Temperature and MaxTokens to agent runtime (#256) (#258) ([daa00fe](https://github.com/umbraco/Umbraco.AI/commit/daa00fe7de991ebaa618e6e331c96d95dbdea128)), closes [#256](https://github.com/umbraco/Umbraco.AI/issues/256) [#258](https://github.com/umbraco/Umbraco.AI/issues/258) [#257](https://github.com/umbraco/Umbraco.AI/issues/257)

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent@17.0.0...Umbraco.AI.Agent@17.1.0) (2026-07-06)

### feat

* **agent:** Backend tool HITL approval ([9dd53a7](https://github.com/umbraco/Umbraco.AI/commit/9dd53a72636ecd4529dd8b6b17e1d8d2d9fdf730)), closes [#212](https://github.com/umbraco/Umbraco.AI/issues/212)

### fix

* **api,agent:** Honor [JsonStringEnumMemberName] in OpenAPI enum schemas ([7af369a](https://github.com/umbraco/Umbraco.AI/commit/7af369af52bcce1bf597b04ea0b40dacb837fb38)), closes [#209](https://github.com/umbraco/Umbraco.AI/issues/209)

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
