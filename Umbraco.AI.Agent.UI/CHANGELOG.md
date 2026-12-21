# Changelog - Umbraco.AI.Agent.UI

All notable changes to Umbraco.AI.Agent.UI will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.5.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.4.2...Umbraco.AI.Agent.UI@17.5.0) (2026-12-21)

### feat

* **agent-ui:** Style markdown tables in chat messages (#881) ([2a0095b](https://github.com/umbraco/Umbraco.AI/commit/2a0095b4f4e2d22215d2222a34f32514663212ea)), closes [#881](https://github.com/umbraco/Umbraco.AI/issues/881) [#880](https://github.com/umbraco/Umbraco.AI/issues/880)
* **agent-ui:** Show remember and forget notes in chat when an agent saves or removes a memory (#850) ([8597ea0](https://github.com/umbraco/Umbraco.AI/commit/8597ea0ddfa5b1b60d0390eb5919ff77a61238fe)), closes [#850](https://github.com/umbraco/Umbraco.AI/issues/850)

## [17.4.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.4.1...Umbraco.AI.Agent.UI@17.4.2) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 17.10.0

## [17.4.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.4.0...Umbraco.AI.Agent.UI@17.4.1) (2026-12-02)

### fix

* **agent,agent-ui,copilot-workspace:** Keep denied tool results and parallel approvals intact (#819) ([b18dde5](https://github.com/umbraco/Umbraco.AI/commit/b18dde55a6267796ad9c335ed6f3edb3dddf0e06)), closes [#819](https://github.com/umbraco/Umbraco.AI/issues/819) [#818](https://github.com/umbraco/Umbraco.AI/issues/818)

## [17.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.3.1...Umbraco.AI.Agent.UI@17.4.0) (2026-11-17)

### feat

* **agent-ui:** Show images in chat messages with click to load for other sites ([e49cd21](https://github.com/umbraco/Umbraco.AI/commit/e49cd2128df645b59b3e6cabc10d79af792a9340))

### fix

* **agent-ui,copilot,copilot-workspace:** Send attached files with a clicked starter prompt ([6fd3ebe](https://github.com/umbraco/Umbraco.AI/commit/6fd3ebedb78a23e026e4ed9cd77e591c5c8d6076)), closes [#769](https://github.com/umbraco/Umbraco.AI/issues/769) [#749](https://github.com/umbraco/Umbraco.AI/issues/749)
* **agent-ui:** Sanitize rendered markdown in chat messages ([20fc6f7](https://github.com/umbraco/Umbraco.AI/commit/20fc6f7ae54428f7b4044da2173bdc42971c22de))

## [17.3.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.3.0...Umbraco.AI.Agent.UI@17.3.1) (2026-11-11)

### fix

* **agent-ui,copilot:** Refresh request context before each follow-up run ([d9df455](https://github.com/umbraco/Umbraco.AI/commit/d9df45528290336584caf4d0298a47d87e821699)), closes [#688](https://github.com/umbraco/Umbraco.AI/issues/688)
* **agent,agent-ui,core:** Remove a guardrail-blocked answer and keep it out of history ([aac801c](https://github.com/umbraco/Umbraco.AI/commit/aac801cb6c93425dee2c738a55f28d5fba3cc65e)), closes [#712](https://github.com/umbraco/Umbraco.AI/issues/712) [#717](https://github.com/umbraco/Umbraco.AI/issues/717)
* **agent,agent-ui:** Cancel the whole turn with an abort signal ([37ce2e0](https://github.com/umbraco/Umbraco.AI/commit/37ce2e0bc04ae2f292c137e5d90cf41897164396)), closes [#692](https://github.com/umbraco/Umbraco.AI/issues/692)
* **agent,agent-ui:** Stop the run when Cancel is pressed ([8fd8252](https://github.com/umbraco/Umbraco.AI/commit/8fd8252592a00305b17a5731e93df578de89dce6)), closes [#692](https://github.com/umbraco/Umbraco.AI/issues/692)

## [17.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.2.0...Umbraco.AI.Agent.UI@17.3.0) (2026-10-19)

### feat

* **agent-ui,copilot,copilot-workspace:** Aggregate starter prompts across agents in Auto mode ([3fc1518](https://github.com/umbraco/Umbraco.AI/commit/3fc151852b3a015d402ddf3b09f1f3efb4546de0))
* **agent-ui,copilot,copilot-workspace:** Render starter prompts in the empty chat state ([9a6723a](https://github.com/umbraco/Umbraco.AI/commit/9a6723a4971e60e9cd0656a31276eaab8c7ddc98))

### fix

* **agent-ui:** Make starter prompt chips readable on narrow chat surfaces ([dd690bf](https://github.com/umbraco/Umbraco.AI/commit/dd690bf00ccb4149e1fe93aa6094cbfca0c5a412))

## [17.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.1.0...Umbraco.AI.Agent.UI@17.2.0) (2026-10-05)

### feat

* **agent-ui,agent:** Send the previous auto pick with each run ([710934c](https://github.com/umbraco/Umbraco.AI/commit/710934c46a8a0d167ad348caa921348001c75b4b))

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.1.0-rc.4...Umbraco.AI.Agent.UI@17.1.0) (2026-10-01)

### feat

* **agent-ui,prompt:** Show an AI-generated notice on chat and prompt responses ([f215b65](https://github.com/umbraco/Umbraco.AI/commit/f215b65daffd1432d7dc5dab66331a4015b91970))
* **settings,agent-ui,prompt,deploy:** Add a setting to control the AI disclosure notice ([88b47bf](https://github.com/umbraco/Umbraco.AI/commit/88b47bfe514728619f741ca1b28711b7b32b2742))
* **settings,agent-ui,prompt:** Make the AI disclosure notice dismissible per location ([09371e9](https://github.com/umbraco/Umbraco.AI/commit/09371e976be664a05b3a15b0e0b0eb6177aab706))

### fix

* **agent-ui,copilot:** Stop the sidebar Copilot recursing when it first binds to an item ([37ea987](https://github.com/umbraco/Umbraco.AI/commit/37ea987720f3c611b6d5f71be269989181a8c57d)), closes [#383](https://github.com/umbraco/Umbraco.AI/issues/383)
* **agent-ui:** Re-arm auto-follow when a consumer swaps the message source ([80d9849](https://github.com/umbraco/Umbraco.AI/commit/80d9849cbbcfc2706c1dad49c3b93691aabd8539))
* **agent-ui:** Stop chat auto-scroll from overriding a manual scroll during streaming ([f4998aa](https://github.com/umbraco/Umbraco.AI/commit/f4998aaf210558f2734e6b01d6a91be2f4a9ce15))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([1030097](https://github.com/umbraco/Umbraco.AI/commit/10300979802a28f8da0f648035162b7854323f53))

### refactor

* **frontend,agent-ui,prompt:** Share one disclosure notice component ([2868eb3](https://github.com/umbraco/Umbraco.AI/commit/2868eb3f4d94ca6f4bb45e8244c37529692a33aa))

## [17.1.0-rc.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.1.0-rc.3...Umbraco.AI.Agent.UI@17.1.0-rc.4) (2026-09-16)

## [17.1.0-rc.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.1.0-rc.2...Umbraco.AI.Agent.UI@17.1.0-rc.3) (2026-09-10)

### fix

* **agent-ui,copilot-workspace:** Stop chat auto-scroll from overriding a manual scroll ([03c381f](https://github.com/umbraco/Umbraco.AI/commit/03c381f9c622f8682e4b08ce0cd2a3fd857022bb)), closes [#348](https://github.com/umbraco/Umbraco.AI/issues/348)
* **conversations,agent-ui:** Stop returning to a conversation duplicating user messages ([5cde524](https://github.com/umbraco/Umbraco.AI/commit/5cde524c75c485ad12a191540c40d96794ac2be5))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([16731d5](https://github.com/umbraco/Umbraco.AI/commit/16731d503e14e622c923fafe913e050863e541d1))

## [17.1.0-rc.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.1.0-rc.1...Umbraco.AI.Agent.UI@17.1.0-rc.2) (2026-08-21)

## [17.1.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.0.1...Umbraco.AI.Agent.UI@17.1.0-rc.1) (2026-08-06)

### feat

* **copilot,agent-ui:** Greet with the item name in the empty chat via an empty-state slot ([c8d8b36](https://github.com/umbraco/Umbraco.AI/commit/c8d8b36bbd8e10b3371383858271929bd56ec592))
* **copilot,agent-ui:** Refocus the contextual copilot with context framing and per-node history ([1de34e4](https://github.com/umbraco/Umbraco.AI/commit/1de34e4a2e1746d5adb2adafa9e1eeafc4c442b7))

### fix

* **agent-ui:** Focus the chat composer once the agents list resolves ([f4d5f6b](https://github.com/umbraco/Umbraco.AI/commit/f4d5f6b9b7a92f6d858692c35143c6cb4c52b8c5))

### refactor

* **agent-ui,copilot:** Rename the empty-state slot to empty-state-message ([5a43dd4](https://github.com/umbraco/Umbraco.AI/commit/5a43dd47ce5f4ebbd324f75238b3bdf06ad618d5))

## [17.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.0.4...Umbraco.AI.Agent.UI@17.0.5) (2026-09-24)

### fix

* **agent-ui:** Clear stale "Calling <tool>..." status once its result arrives ([e92ab1b](https://github.com/umbraco/Umbraco.AI/commit/e92ab1b0d3b012564c70013a40c92ff6ecc39c71))
* **agent-ui:** Never leave a dangling tool_use behind an aborted or cancelled tool call ([1cb1dc1](https://github.com/umbraco/Umbraco.AI/commit/1cb1dc16524a1981ae882b683deabb5a72df59ae))

## [17.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.0.2...Umbraco.AI.Agent.UI@17.0.4) (2026-09-10)

### fix

* **agent-ui:** Re-arm auto-follow when a consumer swaps the message source ([80d9849](https://github.com/umbraco/Umbraco.AI/commit/80d9849cbbcfc2706c1dad49c3b93691aabd8539))
* **agent-ui:** Stop chat auto-scroll from overriding a manual scroll during streaming ([f4998aa](https://github.com/umbraco/Umbraco.AI/commit/f4998aaf210558f2734e6b01d6a91be2f4a9ce15))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([1030097](https://github.com/umbraco/Umbraco.AI/commit/10300979802a28f8da0f648035162b7854323f53))

## [17.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.0.1...Umbraco.AI.Agent.UI@17.0.2) (2026-08-17)

### fix

* **agent-ui:** Move internal-only components out of the shared entry file ([41f3d61](https://github.com/umbraco/Umbraco.AI/commit/41f3d61d6915bbfcaa461b8cd57e7030fc0a4f0a)), closes [#326](https://github.com/umbraco/Umbraco.AI/issues/326) [#324](https://github.com/umbraco/Umbraco.AI/issues/324)

## [17.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@17.0.0...Umbraco.AI.Agent.UI@17.0.1) (2026-07-06)

### fix

* **agent-ui:** Wire backend tool approval into the run controller ([9dd53a7](https://github.com/umbraco/Umbraco.AI/commit/9dd53a72636ecd4529dd8b6b17e1d8d2d9fdf730)), closes [#212](https://github.com/umbraco/Umbraco.AI/issues/212)

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.1...Umbraco.AI.Agent.UI@17.0.0) (2026-06-22)

### ⚠ BREAKING CHANGE

* **agent-ui:** Adopt AG-UI typed multimodal content (image/audio/video/document). The legacy `AGUIBinaryInputContent` shape has been replaced with four spec-defined typed variants (`image`, `audio`, `video`, `document`) with a nested `source: { type, value, mimeType }` discriminator. Custom tool renderers or frontend tools consuming binary content must migrate to the new shapes.

### fix

* **agent-ui,agent:** Align frontend-tool interrupt reason with server ([018b0d8](https://github.com/umbraco/Umbraco.AI/commit/018b0d800ce9c7701f40f07776b92be2af5396fb))

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.0...Umbraco.AI.Agent.UI@1.0.1) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.0-alpha8...Umbraco.AI.Agent.UI@1.0.0) (2026-05-14)

### Notes

First stable 1.0.0 release of the reusable chat UI infrastructure.

## [1.0.0-alpha8](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.0-alpha7...Umbraco.AI.Agent.UI@1.0.0-alpha8) (2026-05-06)

### fix

* **agent-ui:** Constrain markdown images to chat message width ([5d7eb54](https://github.com/umbraco/Umbraco.AI/commit/5d7eb5480fd36dfca31a02cc09e9c1c7758cb001))

## [1.0.0-alpha7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.0-alpha6...Umbraco.AI.Agent.UI@1.0.0-alpha7) (2026-04-30)

### fix

* **agent-ui:** Bump Umbraco CMS peer dependency minimum to 17.3.0 ([342d3e1](https://github.com/umbraco/Umbraco.AI/commit/342d3e1ff10bf9e22be17b5c441a030e0327d4ab))

## [1.0.0-alpha6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.0-alpha5...Umbraco.AI.Agent.UI@1.0.0-alpha6) (2026-04-08)

### feat

* **agent-ui:** Add voice recording button for speech-to-text input ([5548942](https://github.com/umbraco/Umbraco.AI/commit/554894200817e345be510a08cb3c4ff3efd95af3))

## [1.0.0-alpha5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.0-alpha4...Umbraco.AI.Agent.UI@1.0.0-alpha5) (2026-03-26)

### feat

* **agent-ui:** Add file upload support with drag-and-drop, image preview, and multimodal messages ([4dec0d8](https://github.com/umbraco/Umbraco.AI/commit/4dec0d84ecc7990643b9075cfe85317509dfc002))

## [1.0.0-alpha4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.0-alpha3...Umbraco.AI.Agent.UI@1.0.0-alpha4) (2026-03-16)

### fix

* **agent-ui:** Prevent duplicate error messages in chat run controller ([b1d6c20](https://github.com/umbraco/Umbraco.AI/commit/b1d6c20f8b2de2813b99bfaf1e09f46f3634415b))

## [1.0.0-alpha3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.0-alpha2...Umbraco.AI.Agent.UI@1.0.0-alpha3) (2026-03-04)

## [1.0.0-alpha2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.UI@1.0.0-alpha1...Umbraco.AI.Agent.UI@1.0.0-alpha2) (2026-02-17)

* Revert "fix(copilot): Fix agent filtering to handle null context gracefully" ([27e3dd8](https://github.com/umbraco/Umbraco.AI/commit/27e3dd85061a5d194f4371190b55461445c82ead))

### feat

* **agent-ui:** Add resolvedAgent$ observable for auto mode attribution ([964ae28](https://github.com/umbraco/Umbraco.AI/commit/964ae284fc386f5e279da6d2c2b93cc37d2eb256))
* **agent-ui:** Add visual agent attribution to chat messages ([0ff9b5f](https://github.com/umbraco/Umbraco.AI/commit/0ff9b5f2ad97841a1befea7625b49e5ff91c6be6))
* **agent,agent-ui:** Add agent attribution to chat messages ([6a55d65](https://github.com/umbraco/Umbraco.AI/commit/6a55d652dce5088f5b54f14ee188149ecea16d0a))

### refactor

* **core,agent-ui,copilot:** Extract surface contributor into reusable kind ([7e2100c](https://github.com/umbraco/Umbraco.AI/commit/7e2100c5c3a69f81b71988378fc6997f4beaa5c5))
* **core,agent-ui,copilot:** Rename surface kind to agentSurface ([c578ef3](https://github.com/umbraco/Umbraco.AI/commit/c578ef3aa9a88f925241b2ea811dc83563d19a5c))

## [1.0.0-alpha1](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Agent.UI@1.0.0-alpha1) (2026-02-10)

### feat

* **agent-ui,copilot:** Extract shared chat UI into @umbraco-ai/agent-ui package ([71ecf0c](https://github.com/umbraco/Umbraco.AI/commit/71ecf0cf411c2698534332b728bd8be87029fb42))
* **agent-ui,copilot:** Implement entity context contract and move frontend tool repository ([27a29ba](https://github.com/umbraco/Umbraco.AI/commit/27a29ba089bb79bfa12b6102bcae297c624d439f))

### fix

* **agent-ui:** Register custom elements to enable HITL approval rendering ([1d5e1b4](https://github.com/umbraco/Umbraco.AI/commit/1d5e1b4ab2bf8301fade604218924d1b608f4932))
