# Changelog - Umbraco.AI

All notable changes to Umbraco.AI will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@19.1.0...Umbraco.AI@19.2.0) (2026-12-21)

### Breaking (experimental API)

* The experimental Decision feature now uses Microsoft.Extensions.AI's `IDecisionClient`: `IAIDecisionClient` and its `AIDecision*` request, response, question, answer and option types were removed, and `IAIDecisionService`, Decision middleware and Decision capabilities now take and return the M.E.AI types
* The Management API Decision models used by the backoffice Decision UI changed to match

### feat

* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#884) ([ff71f9a](https://github.com/umbraco/Umbraco.AI/commit/ff71f9acf824bf05205465160ccb0814a5d63286)), closes [#884](https://github.com/umbraco/Umbraco.AI/issues/884)
* **core:** Media resources read the file's text (#886) ([215c214](https://github.com/umbraco/Umbraco.AI/commit/215c214caf1b2351d502350ff1621103428681a8)), closes [#886](https://github.com/umbraco/Umbraco.AI/issues/886) [#883](https://github.com/umbraco/Umbraco.AI/issues/883)

### fix

* **core,search,agent,prompt,conversations:** Start SQLite write scopes with a write (#927) ([da65ea5](https://github.com/umbraco/Umbraco.AI/commit/da65ea594b186abe6f5a06e1a0b192d2ddbb4488)), closes [#927](https://github.com/umbraco/Umbraco.AI/issues/927) [#892](https://github.com/umbraco/Umbraco.AI/issues/892) [#901](https://github.com/umbraco/Umbraco.AI/issues/901)
* **core:** Give test graders their own id when saved without one (#899) ([00a67ef](https://github.com/umbraco/Umbraco.AI/commit/00a67ef1c9d2a6e1db59daadb88c1d93c738d0bb)), closes [#899](https://github.com/umbraco/Umbraco.AI/issues/899) [#887](https://github.com/umbraco/Umbraco.AI/issues/887) [#895](https://github.com/umbraco/Umbraco.AI/issues/895)
* **core:** Reject duplicate grader or variation ids when saving a test (#918) ([6212c2b](https://github.com/umbraco/Umbraco.AI/commit/6212c2b6d5e23cfc91c1d679722ab0181b395d37)), closes [#918](https://github.com/umbraco/Umbraco.AI/issues/918) [#907](https://github.com/umbraco/Umbraco.AI/issues/907)
* **core:** Rename the Judge Profile ID label to Judge Profile (#921) ([f5dd6e2](https://github.com/umbraco/Umbraco.AI/commit/f5dd6e2ce5190568bb7c88707f36f5da0568e74a)), closes [#921](https://github.com/umbraco/Umbraco.AI/issues/921) [#909](https://github.com/umbraco/Umbraco.AI/issues/909) [#919](https://github.com/umbraco/Umbraco.AI/issues/919)
* **core:** Report a refused version rollback as 400, not 404 (#937) ([194ab9e](https://github.com/umbraco/Umbraco.AI/commit/194ab9e65444297ce6248814d1dd9d29859fe98a)), closes [#937](https://github.com/umbraco/Umbraco.AI/issues/937) [#923](https://github.com/umbraco/Umbraco.AI/issues/923)
* **core:** Show a readable summary as the embedding audit response (#933) ([36b52b4](https://github.com/umbraco/Umbraco.AI/commit/36b52b46951e131999a04366a95b7f23e0f217c1)), closes [#933](https://github.com/umbraco/Umbraco.AI/issues/933) [#915](https://github.com/umbraco/Umbraco.AI/issues/915)
* **core:** Show the request and answers in Extraction audit entries (#903) ([5bacef0](https://github.com/umbraco/Umbraco.AI/commit/5bacef08b91731add473f2b71db0e5faf865771c)), closes [#903](https://github.com/umbraco/Umbraco.AI/issues/903) [#888](https://github.com/umbraco/Umbraco.AI/issues/888) [#894](https://github.com/umbraco/Umbraco.AI/issues/894)
* **core:** Use PascalCase for every version diff path (#905) ([9861966](https://github.com/umbraco/Umbraco.AI/commit/98619666939f46aaff96b3ddf5ee2a34890f3fab)), closes [#905](https://github.com/umbraco/Umbraco.AI/issues/905) [#848](https://github.com/umbraco/Umbraco.AI/issues/848) [#900](https://github.com/umbraco/Umbraco.AI/issues/900) [#849](https://github.com/umbraco/Umbraco.AI/issues/849)

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@19.0.0...Umbraco.AI@19.1.0) (2026-12-14)

### feat

* **core:** Declare default model so unsupported settings are removed ([5a84bdc](https://github.com/umbraco/Umbraco.AI/commit/5a84bdc38ac0d120c55de4fa33a9819805fb5baa))

### fix

* **core:** Add a typed name that matches a suggestion when clicking away from a picker, and flag one that matches none, closes [#873](https://github.com/umbraco/Umbraco.AI/issues/873)

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@19.0.0-rc.1...Umbraco.AI@19.0.0) (2026-12-10)

### ⚠ BREAKING CHANGES

* Knowledge sets are opt-in per agent and prompt: installing a package no longer makes its knowledge sets available to every request. A set reaches an agent or prompt only when assigned to it (or passed as an override). On upgrade, existing standard agents and prompts are given every installed set once.

### feat

* **core,agent,prompt,automate,agent-deploy,prompt-deploy,copilot-workspace:** Granular permissions (#805) ([d7fe168](https://github.com/umbraco/Umbraco.AI/commit/d7fe168530eb367876942d6805113655bdbe0cb1)), closes [#805](https://github.com/umbraco/Umbraco.AI/issues/805) [#779](https://github.com/umbraco/Umbraco.AI/issues/779)
* **core,search:** Let the AI find unpublished pages (#839) ([3d4d576](https://github.com/umbraco/Umbraco.AI/commit/3d4d5764f61e9b6f3ee56b4997ad609719a140e3)), closes [#839](https://github.com/umbraco/Umbraco.AI/issues/839) [#832](https://github.com/umbraco/Umbraco.AI/issues/832) [#833](https://github.com/umbraco/Umbraco.AI/issues/833) [#821](https://github.com/umbraco/Umbraco.AI/issues/821)
* **core:** Expose where usage statistics switch from daily to hourly rows ([29a5b84](https://github.com/umbraco/Umbraco.AI/commit/29a5b840c5ccf33c89d60269c096899b9ca65bc0))
* Make knowledge sets opt-in per agent and prompt (v19) (#848) ([192e4e6](https://github.com/umbraco/Umbraco.AI/commit/192e4e6d11afc6188ded79cb76a6e43869c2636c)), closes [#848](https://github.com/umbraco/Umbraco.AI/issues/848) [#849](https://github.com/umbraco/Umbraco.AI/issues/849)

### fix

* **core,copilot:** Refuse AI writes to a language a page doesn't have (#829) ([b410bc4](https://github.com/umbraco/Umbraco.AI/commit/b410bc403e0347f28e923404d264b0a24cbb37d8)), closes [#829](https://github.com/umbraco/Umbraco.AI/issues/829) [#827](https://github.com/umbraco/Umbraco.AI/issues/827)
* **core,search:** Read culture-variant content in the requested culture (#823) ([8dd3239](https://github.com/umbraco/Umbraco.AI/commit/8dd32391571d06130fdce760ef3288d7c7c08ee1)), closes [#823](https://github.com/umbraco/Umbraco.AI/issues/823) [#821](https://github.com/umbraco/Umbraco.AI/issues/821)
* **core,search:** Record a cancelled AI call as Cancelled, not as an error ([947ea8a](https://github.com/umbraco/Umbraco.AI/commit/947ea8a1a846e2cd0cf22fbaed23d28f54016d23))
* **core:** Check every address the web fetch tool connects to (v19) (#794) ([1db6339](https://github.com/umbraco/Umbraco.AI/commit/1db6339fe7c39b2a35aa61fe950a05963c07867b)), closes [#794](https://github.com/umbraco/Umbraco.AI/issues/794) [#783](https://github.com/umbraco/Umbraco.AI/issues/783)
* **core:** Check language access when publishing all languages (#837) ([c9a11fd](https://github.com/umbraco/Umbraco.AI/commit/c9a11fd1d55d1bba3a5c0f53855ba667a77ea25d)), closes [#837](https://github.com/umbraco/Umbraco.AI/issues/837) [#835](https://github.com/umbraco/Umbraco.AI/issues/835)
* **core:** Check property values in content and media create/update tools ([c01c2ac](https://github.com/umbraco/Umbraco.AI/commit/c01c2ac1c5aab93c156ba0b9304974d8458d6640)), closes [#768](https://github.com/umbraco/Umbraco.AI/issues/768) [#767](https://github.com/umbraco/Umbraco.AI/issues/767)
* **core:** Keep the Analytics date range picker right-aligned when views add tabs ([810cbeb](https://github.com/umbraco/Umbraco.AI/commit/810cbeb1629dcd0dbc64e169957b474f3bbad5d9))
* **core:** Refuse AI writes to shared fields a user can't edit (#841) ([5d8b59a](https://github.com/umbraco/Umbraco.AI/commit/5d8b59aa68ca9dac7832d0aa2cf2b8bc33507dc2)), closes [#841](https://github.com/umbraco/Umbraco.AI/issues/841) [#834](https://github.com/umbraco/Umbraco.AI/issues/834)
* **core:** Reject Multi URL Picker links without a target in set_value ([4e42ad3](https://github.com/umbraco/Umbraco.AI/commit/4e42ad356ef568b228cd29468c882504c9c01861)), closes [#763](https://github.com/umbraco/Umbraco.AI/issues/763) [#764](https://github.com/umbraco/Umbraco.AI/issues/764) [#746](https://github.com/umbraco/Umbraco.AI/issues/746)
* **core:** Return every picked context when the AI Context Picker allows multiple (#817) ([9557729](https://github.com/umbraco/Umbraco.AI/commit/95577292a05c2e45192a389267140eb22c7fdb85)), closes [#817](https://github.com/umbraco/Umbraco.AI/issues/817) [#815](https://github.com/umbraco/Umbraco.AI/issues/815) [#802](https://github.com/umbraco/Umbraco.AI/issues/802)
* **core:** Save AI-added Multi URL Picker links with their target ([3014fd5](https://github.com/umbraco/Umbraco.AI/commit/3014fd5b96c4c87bad19e71579ae41c4fcd91299)), closes [#746](https://github.com/umbraco/Umbraco.AI/issues/746)
* **core:** Save block settings with the configured settings element type ([cfe24e3](https://github.com/umbraco/Umbraco.AI/commit/cfe24e324c1d8fb9c22af8c695386d654f1c8923)), closes [#747](https://github.com/umbraco/Umbraco.AI/issues/747)
* **core:** Stop unrecognised property values failing content tools with an object cycle ([ab74fd5](https://github.com/umbraco/Umbraco.AI/commit/ab74fd5ae9b98db9454abe4f87eedfb94f86b5ef)), closes [#754](https://github.com/umbraco/Umbraco.AI/issues/754) [#760](https://github.com/umbraco/Umbraco.AI/issues/760)
* **core:** Tell agents the search tool only finds published content ([9be8b9d](https://github.com/umbraco/Umbraco.AI/commit/9be8b9d54c15528c45c31d6d7e4567a5692c963c))
* **deps,core,search,agent-ui:** Move to Umbraco CMS 19.0.0-rc4 and Microsoft.Extensions.AI 11 ([da4f3ee](https://github.com/umbraco/Umbraco.AI/commit/da4f3eeb6c69fc0886598c4c1d6dd75b7966019c))

### perf

* **core:** Load picked AI contexts in one query (#799) ([94e9746](https://github.com/umbraco/Umbraco.AI/commit/94e97465afdff8d1c41f24f0a5cb276b9781c003)), closes [#799](https://github.com/umbraco/Umbraco.AI/issues/799)

### Internal

* Built on Umbraco CMS 19.0.0 and Umbraco Analytics UI 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.7.0...Umbraco.AI@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.
* **core:** Removed the chat, embedding and speech-to-text members marked "Will be removed in v3". Use the builder overloads instead (`GetChatResponseAsync(configure, messages)`, `StreamChatResponseAsync`, `CreateChatClientAsync`, `GenerateEmbeddingAsync(configure, value)`, `GenerateEmbeddingsAsync(configure, values)`, `CreateEmbeddingGeneratorAsync`, `TranscribeAsync(configure, audioStream)`, `CreateSpeechToTextClientAsync`). `WithAlias` is required; pass `"chat"`, `"embedding"` or `"speech-to-text"` to keep the old log and audit names.
* **core:** Removed `AISerializedProperty` (unused since 1.2.0; entity data lives in `AISerializedEntity.Data`).
* **core:** The usage analytics GET endpoints are obsolete (removal in v20). Use `usage-overview` in place of `usage-summary` and `usage-time-series`, and `usage-breakdown` in place of the four `usage-by-*` endpoints.
* **core:** `SearchUmbracoTool` no longer takes `IExamineManager`. Ranking and word matching now come from CMS core search, so results differ from v18.
* **core:** Moves to ImageSharp 4. A fully opaque RGBA PNG image input is now re-encoded as JPEG before it is sent.

### feat

* **core,agent,prompt,copilot-workspace:** Place entity actions in CMS 19 action groups ([b15e020](https://github.com/umbraco/Umbraco.AI/commit/b15e0203b57af7fe308cfe0009f44ba2a12988eb))
* **core,agent,prompt:** Group AI property actions under an AI action group ([03d6306](https://github.com/umbraco/Umbraco.AI/commit/03d6306230651949ae067ede736f670180a04bea))
* **core:** Add AIClientRetryPolicy that doesn't retry an out-of-credit reply ([6ac9bba](https://github.com/umbraco/Umbraco.AI/commit/6ac9bbaa8f38a754e5bf3da12d89de26b19281de)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)
* **core:** Add the usage dashboard adapter for Analytics.UI ([dc4cf8c](https://github.com/umbraco/Umbraco.AI/commit/dc4cf8cb4618a9a1de43c5a6f3cec55bec3316d3))
* **core:** Add usage overview and breakdown endpoints for the Analytics.UI dashboard ([5925124](https://github.com/umbraco/Umbraco.AI/commit/5925124d7c68b234bdebada40f195b1a651132a5))
* **core:** Put the usage date range in the header and make every tile a chart metric ([cf7bc85](https://github.com/umbraco/Umbraco.AI/commit/cf7bc853f88f8c73a31c590af69c183159be728b)), closes [umbraco/Umbraco.Analytics.UI#42](https://github.com/umbraco/Umbraco.Analytics.UI/issues/42)
* **core:** Rebuild the usage dashboard on Umbraco.Analytics.UI ([6e4238b](https://github.com/umbraco/Umbraco.AI/commit/6e4238b66675bf9c349b27be7fb4feb1bd6a77ec))
* **core:** Show cached input under the Input tokens tile and keep empty periods on the chart ([b8d1ef5](https://github.com/umbraco/Umbraco.AI/commit/b8d1ef5da62117e5d4c1488cbde7194849213621))

### fix

* **agent,agent-ui,core:** Remove a guardrail-blocked answer and keep it out of history ([5074e51](https://github.com/umbraco/Umbraco.AI/commit/5074e512620d317bbd5f4b5115b8cf2c55a8e1c0)), closes [#712](https://github.com/umbraco/Umbraco.AI/issues/712) [#717](https://github.com/umbraco/Umbraco.AI/issues/717)
* **core,automate:** Recognise OpenAI's credit_balance_exhausted reply as out of credit ([54fc0eb](https://github.com/umbraco/Umbraco.AI/commit/54fc0ebe7e7eaaa9477e525077f1c63573cb4e8e)), closes [#702](https://github.com/umbraco/Umbraco.AI/issues/702) [#709](https://github.com/umbraco/Umbraco.AI/issues/709) [#720](https://github.com/umbraco/Umbraco.AI/issues/720)
* **core,openai,anthropic:** Use single-select dropdowns for single-choice settings ([a03e1a1](https://github.com/umbraco/Umbraco.AI/commit/a03e1a131ef99735593c81c82728ed7f2f4f79c5))
* **core,prompt,agent,conversations,search:** Run database migrations before other packages start ([72f391b](https://github.com/umbraco/Umbraco.AI/commit/72f391ba1e3a6f133b16d673bc487661e6818275))
* **core:** Don't fail get-content on pages with member pickers ([e6ee0cf](https://github.com/umbraco/Umbraco.AI/commit/e6ee0cf1597ecdb90aed32bde7190e9be9bcabd0))
* **core:** Fill hourly usage on the oldest day that has hourly rows ([d8c8c0a](https://github.com/umbraco/Umbraco.AI/commit/d8c8c0a951990b9bd8442b04753b4bde5955128c))
* **core:** Handle CMS 19 reusable blocks and per-culture segments in block operations ([a7a5d42](https://github.com/umbraco/Umbraco.AI/commit/a7a5d42ca332cc1bc2cde516d68d9d303a0f7092))
* **core:** Handle CMS 19's single media and URL pickers and new multi pickers ([25cdfcf](https://github.com/umbraco/Umbraco.AI/commit/25cdfcf9e2f2bfe9998513ae461cba32cba7101e))
* **core:** Read Markdown editor properties as text in get_umbraco_content ([eba9fd5](https://github.com/umbraco/Umbraco.AI/commit/eba9fd54d8a77e6feb7044eed48ba1b08d428039))
* **core:** Read rich text properties as text in get_umbraco_content ([c941b21](https://github.com/umbraco/Umbraco.AI/commit/c941b2106029259901d4da6d340db7b314f235da))
* **core:** Refuse content writes CMS 19 would silently drop without invariant-for-variant access ([a3d1b3c](https://github.com/umbraco/Umbraco.AI/commit/a3d1b3cf3613941bc9e608aa44d29ff42f0cea2d))
* **core:** Say the account is out of credit instead of "rate limit reached" ([32c042b](https://github.com/umbraco/Umbraco.AI/commit/32c042b76ab95f5420607976deb44b23ff6f9635)), closes [#702](https://github.com/umbraco/Umbraco.AI/issues/702)

## [18.7.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.6.1...Umbraco.AI@18.7.0) (2026-11-03)

### feat

* **core:** Add an experimental Extraction capability that pulls typed values (text, number, date, time, date-time, duration and lists) out of text, enabled with the `Umbraco:AI:Experimental:Extraction` feature flag. Includes `IAIExtractionService`, an `extraction/extract` Management API endpoint, `UaiExtractionController` in `@umbraco-ai/core`, Extraction profiles, a default Extraction profile setting and an Extraction field list property editor. Off by default ([15b10a0](https://github.com/umbraco/Umbraco.AI/commit/15b10a079cb7e236fbf92581e89033d43871a5a8))
* **core:** Make audit log tool argument and result limits configurable ([e06dfa9](https://github.com/umbraco/Umbraco.AI/commit/e06dfa92c86339fde4fbd04584f3a9999f126815))

### fix

* **api:** Keep option keys as sent in Decision choice probabilities ([ca8e9db](https://github.com/umbraco/Umbraco.AI/commit/ca8e9dbeda862761f5bfea45dccccb4a5f4ce6e0))
* **core:** Check the experimental flag inside the Decision and Image Generation services ([f50752d](https://github.com/umbraco/Umbraco.AI/commit/f50752d020a46340723631ccc091ba8bc02880ac)), closes [#660](https://github.com/umbraco/Umbraco.AI/issues/660)
* **core:** Keep the document template when AI content tools save ([915ef4d](https://github.com/umbraco/Umbraco.AI/commit/915ef4d49093fb685000b577e83147e78ecdcde4)), closes [#645](https://github.com/umbraco/Umbraco.AI/issues/645)
* **core:** Leave new content's template to the CMS default ([d2fccea](https://github.com/umbraco/Umbraco.AI/commit/d2fccea18acb171036f36a1445f8e189233bcf9f))
* **core:** Redact audit log tool content before escaping and truncation ([6e1bad6](https://github.com/umbraco/Umbraco.AI/commit/6e1bad653ef205f17dd821b365ec60bd79fdbbcf))
* **core:** Stop AI content and media write tools losing data they didn't touch ([56f189d](https://github.com/umbraco/Umbraco.AI/commit/56f189d2f6f9aa9ead58d053069044f8fc82a24c)), closes [#666](https://github.com/umbraco/Umbraco.AI/issues/666)
* **imagegeneration:** Mark image builder guardrail methods obsolete ([2c6426e](https://github.com/umbraco/Umbraco.AI/commit/2c6426ea80705cfd2008805e6787b16687d17b73))

## [18.6.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.6.0...Umbraco.AI@18.6.1) (2026-10-26)

### fix

* **core:** Check section access before content and media tool operations ([7dca14d](https://github.com/umbraco/Umbraco.AI/commit/7dca14d06d0b4fda5f6c9a8ffa103132ca399de1))
* **core:** Limit content and media read tools to what the acting user can access ([8118587](https://github.com/umbraco/Umbraco.AI/commit/8118587ad5ae59d1bbcae2dfaf4f5677ff9fe25b))
* **core:** Limit search_umbraco to what the acting user can access ([f90d0b7](https://github.com/umbraco/Umbraco.AI/commit/f90d0b7d66110ff7855b3dcf6608d2a147c4ebc4))

## [18.6.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.5.2...Umbraco.AI@18.6.0) (2026-10-19)

### feat

* **core:** Add an experimental Decision capability for typed yes/no, pick-one and score questions, enabled with the `Umbraco:AI:Experimental:Decision` feature flag. Includes `IAIDecisionService`, a `decision/ask` Management API endpoint, `UaiDecisionController` in `@umbraco-ai/core`, Decision profiles, a default Decision profile setting, a Decision question list property editor, a Decision Judge test grader and a Decision Safety Judge guardrail evaluator. Off by default ([cbc26ab](https://github.com/umbraco/Umbraco.AI/commit/cbc26ab56fd626cb7f0d988bd91165dc55078829)), closes [#419](https://github.com/umbraco/Umbraco.AI/issues/419)
* **api:** Expose test run call counts and per-model token usage ([a1c6b84](https://github.com/umbraco/Umbraco.AI/commit/a1c6b84bed8288575fe06b5cea076ac43888f7c7))
* **core,automate:** Add a key/value list editor for Ask pick-one options ([9c8ea42](https://github.com/umbraco/Umbraco.AI/commit/9c8ea42444272ec723166ba0149525bc2e81cfa7))
* **core,prompt,agent:** Let packages create items with a known Id ([a781dd4](https://github.com/umbraco/Umbraco.AI/commit/a781dd4d1be3241e1d491eef28e1d3db31008970)), closes [#545](https://github.com/umbraco/Umbraco.AI/issues/545) [#544](https://github.com/umbraco/Umbraco.AI/issues/544)
* **core,prompt:** Add call duration and failed call count to test run usage ([d2df2e6](https://github.com/umbraco/Umbraco.AI/commit/d2df2e676ce4250de864136ed08db30b7887edd5))
* **core:** Add AIRequiresCapability marker for evaluators and graders ([b69d9d1](https://github.com/umbraco/Umbraco.AI/commit/b69d9d1ec9c5d608a85cf0fc5a27d92ad5879b41))
* **core:** Add AITestOutcome.Usage and obsolete the always-null TokenUsage ([5327082](https://github.com/umbraco/Umbraco.AI/commit/5327082cfcc2730b57481fe46767d29548b10a3b))
* **core:** Add call counts and per-model breakdown to test token usage ([dcb0e2a](https://github.com/umbraco/Umbraco.AI/commit/dcb0e2a8489a8c918cda2278fafdf3209131e3d9))
* **core:** Hide capability-bound evaluators and graders from listings ([dcf6a67](https://github.com/umbraco/Umbraco.AI/commit/dcf6a6756aa2ce1282ecd94f023943acafc78c90))
* **core:** Let packages create tests, runs and log entries with a known Id ([637d8c4](https://github.com/umbraco/Umbraco.AI/commit/637d8c4f679c716bfff69f0c760c00bb2e377f2a))
* **core:** Populate test run token usage for graders ([4d112ec](https://github.com/umbraco/Umbraco.AI/commit/4d112ecb5865c764265edeabb662240c89e9bb92))
* **core:** Show test run token usage as readable values instead of raw JSON ([13b7c4f](https://github.com/umbraco/Umbraco.AI/commit/13b7c4f78dd9a849c74600ca19f75c7544880186)), closes [#523](https://github.com/umbraco/Umbraco.AI/issues/523)
* **core:** Show the input next to each grader result ([9a757f6](https://github.com/umbraco/Umbraco.AI/commit/9a757f6410e6811a9f3ad816d0ca6bf20b8b6215)), closes [#506](https://github.com/umbraco/Umbraco.AI/issues/506)
* **core:** Show the prompt or agent alias in the AI log ([c03a64d](https://github.com/umbraco/Umbraco.AI/commit/c03a64d532dfac055d706fb2ed39b94f014ea13a)), closes [#500](https://github.com/umbraco/Umbraco.AI/issues/500)
* **core:** Show the weighted score on the test overview and run list ([12cdbe9](https://github.com/umbraco/Umbraco.AI/commit/12cdbe979498f9b136ccb34536aa6a61a78583bc)), closes [#507](https://github.com/umbraco/Umbraco.AI/issues/507)
* **core:** Show token usage, AI call time and failed calls in test run comparisons ([be4f868](https://github.com/umbraco/Umbraco.AI/commit/be4f868041165aef5eec407da49663d76b8dd721)), closes [#522](https://github.com/umbraco/Umbraco.AI/issues/522)
* **core:** Split test run token usage by feature ([0549dd3](https://github.com/umbraco/Umbraco.AI/commit/0549dd32863c277e0f1462b1decf6e0e4929a921))

### fix

* **core,agent,copilot-workspace:** Show the real reason when an AI management request fails ([0351908](https://github.com/umbraco/Umbraco.AI/commit/0351908373d8b2b1268912f43854b4bb9204338a))
* **core,agent,prompt:** Count agent and prompt runs, not every AI call in them ([60ec260](https://github.com/umbraco/Umbraco.AI/commit/60ec260e18453f2eba8af840ad9b5a450f903136)), closes [#564](https://github.com/umbraco/Umbraco.AI/issues/564)
* **core,agent:** Keep each AI call's runtime context to its own async flow ([eb1ff0c](https://github.com/umbraco/Umbraco.AI/commit/eb1ff0cd9e9e2f31a7c5f356f47192a03330e6ed))
* **core,deploy:** Validate default profile capabilities when saving settings ([0c2c310](https://github.com/umbraco/Umbraco.AI/commit/0c2c310c011aa910d9454b6f18bb76aa620f4796))
* **core:** Carry the caller's scope through streams and document per-flow contexts ([6bbce45](https://github.com/umbraco/Umbraco.AI/commit/6bbce45e3d1a3490ccd23ff10a30396d6512ea1d))
* **core:** Clearer context tool message when a call has no on-demand resources ([d6de559](https://github.com/umbraco/Umbraco.AI/commit/d6de55900054eeebd97cd4238fbd283d17f609ac))
* **core:** Count a nested AI call's time once, not again in its parent ([0e677ec](https://github.com/umbraco/Umbraco.AI/commit/0e677ecf001af8c6b0956c54a4abc4e7c8c03b84)), closes [#563](https://github.com/umbraco/Umbraco.AI/issues/563)
* **core:** Fail on an unknown profile alias instead of using the default profile ([ef5efdc](https://github.com/umbraco/Umbraco.AI/commit/ef5efdc0b00e1f51a78bea83240705003099245e))
* **core:** Give each AI capability its own icon ([8fa7719](https://github.com/umbraco/Umbraco.AI/commit/8fa77190855be7023e35a99ddcb128e0fa35eed9))
* **core:** Give nested AI calls their own runtime context ([fc5db41](https://github.com/umbraco/Umbraco.AI/commit/fc5db41c413359a48e41ccd086c720faf810e378))
* **core:** Group live and aggregated usage statistics the same way ([3b11323](https://github.com/umbraco/Umbraco.AI/commit/3b1132369b93a169b14fe223be1cd74c9280dbe8)), closes [#565](https://github.com/umbraco/Umbraco.AI/issues/565)
* **core:** Keep each AI call's resolved context to its own async flow ([d78b5c4](https://github.com/umbraco/Umbraco.AI/commit/d78b5c479956b9faafee17fb422e7c3bd0b36a09)), closes [#524](https://github.com/umbraco/Umbraco.AI/issues/524)
* **core:** Keep the caller's chat options when applying a runtime override ([4f1a84b](https://github.com/umbraco/Umbraco.AI/commit/4f1a84bc171d138ca893bc8ebe67101e14c522ff))
* **core:** Keep the usage record when an AI call is cancelled ([23a5716](https://github.com/umbraco/Umbraco.AI/commit/23a571689308e31f3d3fba0f3f7117d7f3ed43f6)), closes [#531](https://github.com/umbraco/Umbraco.AI/issues/531)
* **core:** Link nested AI calls to their parent audit entry ([139a3fa](https://github.com/umbraco/Umbraco.AI/commit/139a3fa83d8cb07d6697ee7c59bf9af0e5aff400)), closes [#529](https://github.com/umbraco/Umbraco.AI/issues/529)
* **core:** Make guardrail rule list and editor text translatable ([665eeda](https://github.com/umbraco/Umbraco.AI/commit/665eeda15ea44fb265f7c881610700be7fabaa6c))
* **core:** Make test variation fields optional so they inherit from the test ([2635cd4](https://github.com/umbraco/Umbraco.AI/commit/2635cd4e82bf2943d481753ebbc6dcca60a7b454)), closes [#508](https://github.com/umbraco/Umbraco.AI/issues/508)
* **core:** Open the editor when clicking a guardrail rule, grader or variation row ([1d7ad21](https://github.com/umbraco/Umbraco.AI/commit/1d7ad212637c7d92778458683994b3c7e1b805db)), closes [#501](https://github.com/umbraco/Umbraco.AI/issues/501)
* **core:** Open the mock entity editor when clicking its row ([5c274f1](https://github.com/umbraco/Umbraco.AI/commit/5c274f1777a742a231bba360d06d6a8937d01f56))
* **core:** Put Umbraco AI trace tags on the call's own gen_ai span ([9518f6a](https://github.com/umbraco/Umbraco.AI/commit/9518f6a5a6560445ec608332163d0f54d08d0c45)), closes [#562](https://github.com/umbraco/Umbraco.AI/issues/562)
* **core:** Re-register the block entity adapter for prompts, kept out of Copilot detection ([8aca150](https://github.com/umbraco/Umbraco.AI/commit/8aca150eb609d7db47a682b97ce94e830f9c779b)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343) [#514](https://github.com/umbraco/Umbraco.AI/issues/514)
* **core:** Read a stored usage status number as failed, not as an unknown status ([f8c633d](https://github.com/umbraco/Umbraco.AI/commit/f8c633df7bdb21e43da6d6881555f8fe8f6d158f)), closes [#541](https://github.com/umbraco/Umbraco.AI/issues/541)
* **core:** Record guardrail-blocked calls as Blocked in usage analytics ([6049120](https://github.com/umbraco/Umbraco.AI/commit/604912028ad21170354454282175dce30b6444d4))
* **core:** Record non-streamed chat responses that end on a provider error as failed ([78d999f](https://github.com/umbraco/Umbraco.AI/commit/78d999f7c44016ca95233082277d4826aae2b377))
* **core:** Record usage analytics against the model captured at call start ([cdfdd0f](https://github.com/umbraco/Umbraco.AI/commit/cdfdd0fa1111e4a44f807ce8f437209aa2f0c602))
* **core:** Record who authored each version separately from who archived it ([15e5589](https://github.com/umbraco/Umbraco.AI/commit/15e558999bc779432aee6fc43433307a728e98c5)), closes [#497](https://github.com/umbraco/Umbraco.AI/issues/497)
* **core:** Report chat responses that end on a provider error as failed in Executed notifications ([a860391](https://github.com/umbraco/Umbraco.AI/commit/a86039119091c6e5793919f59245dfd23009a93f))
* **core:** Show all recorded usage on the dashboard while aggregation catches up ([e96bc09](https://github.com/umbraco/Umbraco.AI/commit/e96bc0931c2ca2e2e12b90de099a669e1dd6a6de)), closes [#530](https://github.com/umbraco/Umbraco.AI/issues/530)
* **core:** Show each profile's model in the profile picker ([2dae26e](https://github.com/umbraco/Umbraco.AI/commit/2dae26ed2c4ebefa89d039d8e315d6cc78154c00)), closes [#504](https://github.com/umbraco/Umbraco.AI/issues/504)
* **core:** Show readable phase and action labels on guardrail rules ([db9f178](https://github.com/umbraco/Umbraco.AI/commit/db9f178b69d0708980fc63af96e421048dd6a445)), closes [#502](https://github.com/umbraco/Umbraco.AI/issues/502)
* **core:** Stop empty variation fields overriding the test's values ([6cd4b22](https://github.com/umbraco/Umbraco.AI/commit/6cd4b22cf482e68bdef2f1e710b78f1a22f28a9f)), closes [#508](https://github.com/umbraco/Umbraco.AI/issues/508)
* **core:** Use clearer embedding and speech-to-text icons ([7d0be88](https://github.com/umbraco/Umbraco.AI/commit/7d0be88f955d1ec43000d1141cb898cc7cb509d1))
* **core:** Use shared general terms in the guardrail rule editor ([ac069e1](https://github.com/umbraco/Umbraco.AI/commit/ac069e178f07781a19e1a42cd4221e741268e2e0))
* **core:** Wait for every hour of a day before rolling it up ([a34f3d4](https://github.com/umbraco/Umbraco.AI/commit/a34f3d48c28763c117929b661818c7f7cef96ac2))

## [18.5.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.5.1...Umbraco.AI@18.5.2) (2026-10-07)

### fix

* **core:** Don't require AI section access for shared picker lookups ([e85fac8](https://github.com/umbraco/Umbraco.AI/commit/e85fac8d882c8b3508828514487f7bbf4bdab906)), closes [#509](https://github.com/umbraco/Umbraco.AI/issues/509)
* **ui:** Rename analytics Dashboard tab to Usage ([6f8bb59](https://github.com/umbraco/Umbraco.AI/commit/6f8bb5948c3da609d83ce17b4566d572038c2f83))

## [18.5.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.5.0...Umbraco.AI@18.5.1) (2026-10-06)

### fix

* **core:** Stop content write tools wiping pickers and dropdowns on save ([412edf6](https://github.com/umbraco/Umbraco.AI/commit/412edf698e039bbbcc7f522ef298865a1a2033f7))
* **core:** Content value tools now use the item's only culture when none is given, or return an error listing the available cultures
* **core:** `set_umbraco_content_value` now restores the previous value and returns an error when a value in the wrong shape would be saved as empty

## [18.5.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.4.0...Umbraco.AI@18.5.0) (2026-10-05)

### feat

* **core,agent:** Add tool executing and executed notifications ([739cc8c](https://github.com/umbraco/Umbraco.AI/commit/739cc8c51d784066f04cb183152d1752ff445bb6))

### fix

* **core,copilot:** Respect culture variance for values inside blocks ([7180f55](https://github.com/umbraco/Umbraco.AI/commit/7180f55dfd890f36dcc0fa7738a55a618a48f7a2)), closes [#450](https://github.com/umbraco/Umbraco.AI/issues/450)
* **core:** Let 17.x sites upgrade past the AddCachedInputTokens migration ([2587d40](https://github.com/umbraco/Umbraco.AI/commit/2587d4012527b6c7973e6156f40f03f4bf3aff58))
* **core:** Report failed typed tools as failed in AIToolExecutedNotification ([8e57e96](https://github.com/umbraco/Umbraco.AI/commit/8e57e96fbbf9ee127edbf21733bc2d72bf1270f2))
* **core:** Send the chat profile's system prompt to the model ([bb6f142](https://github.com/umbraco/Umbraco.AI/commit/bb6f1423a076abc18e2785d37c05a7c5780f0c80))
* **imagegeneration:** Record token usage on image generation audit-log entries ([7824820](https://github.com/umbraco/Umbraco.AI/commit/7824820684f1143b4a4c21e0c15ae17ca30623c8)), closes [#473](https://github.com/umbraco/Umbraco.AI/issues/473)

## [18.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.4.0-rc.4...Umbraco.AI@18.4.0) (2026-10-01)

### feat

* **core,agent:** Only interrupt the editor for actions they can't undo themselves ([9ccebc8](https://github.com/umbraco/Umbraco.AI/commit/9ccebc8906fa8eea739ef6cdf66771d608524726))
* **core:** Allow text and Office file extensions through the Umbraco media resolver ([5445137](https://github.com/umbraco/Umbraco.AI/commit/54451374f781004e23d315f84813d522c347fb36))
* **core:** Extract file content when a Media entity is the active Copilot context ([5c604d6](https://github.com/umbraco/Umbraco.AI/commit/5c604d643358d890e7eec264ee1db78b7d66c035))
* **core:** Extract text from plain-text file attachments (csv, txt, md) ([ac97ee2](https://github.com/umbraco/Umbraco.AI/commit/ac97ee2b79afe7e39870b6125403ad8aca7f9528))
* **settings,agent-ui,prompt,deploy:** Add a setting to control the AI disclosure notice ([c292e59](https://github.com/umbraco/Umbraco.AI/commit/c292e59f84a17a88d5f2b6caf4c12b1e4e1e3817))
* **settings,agent-ui,prompt:** Make the AI disclosure notice dismissible per location ([6976bac](https://github.com/umbraco/Umbraco.AI/commit/6976bac026e9268fb0e715e6b1ea5cc0604c3c58))

### fix

* **agent,core:** Make client-ready dual-reachable to fix hanging agent-load promise ([635e5f2](https://github.com/umbraco/Umbraco.AI/commit/635e5f24ed8f28a9042ae9c121ed40602d99d015))
* **agent,frontend:** Show text instead of raw keys in agent delete prompts and labels ([b781bd7](https://github.com/umbraco/Umbraco.AI/commit/b781bd702705ff9c898bfd59edcc2750ef4e2a6e))
* **core,agent,copilot:** Add missing tool and surface translations ([c242b61](https://github.com/umbraco/Umbraco.AI/commit/c242b6122f43d61c41297ef6896a3efa971884de)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core,agent:** Turn on throwOnError so a failed request always shows a notification ([ff9cb17](https://github.com/umbraco/Umbraco.AI/commit/ff9cb17b4bec6515ce23a26d71f61e9510550543))
* **core:** Actually fix block labels in the Copilot context selector ([5e8be5f](https://github.com/umbraco/Umbraco.AI/commit/5e8be5fcaa51a6ded8ce200fc50ab6bae01983cd)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)
* **core:** Add translations for the content and media write tools ([ed7f3a1](https://github.com/umbraco/Umbraco.AI/commit/ed7f3a1952f3cec367b3fd0a7ea7042a38e08852)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core:** Contribute the entity the user actually selected, not the last-detected one ([2e52410](https://github.com/umbraco/Umbraco.AI/commit/2e52410e077c15ae0633b9970442a76e2443bfa5))
* **core:** Disable the block entity adapter in the Copilot context selector ([29bb1f1](https://github.com/umbraco/Umbraco.AI/commit/29bb1f124d4ff5d953b7df17449243066581b1c3)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)
* **core:** Ensure an Umbraco context exists for content read tools ([1e3c64c](https://github.com/umbraco/Umbraco.AI/commit/1e3c64cf842c96dd359f675cc837e6b96c2840d4))
* **core:** Fail audit logs left Running after the process stops mid-call ([34cde4e](https://github.com/umbraco/Umbraco.AI/commit/34cde4e7ce93bf5a6206fe24bdf261eb795f8de1)), closes [#442](https://github.com/umbraco/Umbraco.AI/issues/442)
* **core:** Fall back to metadata-only context when file extraction throws ([5746230](https://github.com/umbraco/Umbraco.AI/commit/5746230f93465cb1f8c261f4c8e671921e129056))
* **core:** Fall back to tool/scope names when no localization key exists ([dfc423e](https://github.com/umbraco/Umbraco.AI/commit/dfc423e6d47050b8b1b17e0634381833f0b41a44)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core:** Give each block its own label in the Copilot context selector ([d53b1e7](https://github.com/umbraco/Umbraco.AI/commit/d53b1e7145d8bf8bbe8dd66da513e9c8ca48cbdd))
* **core:** Log a guardrail-blocked audit entry as a warning, not an error ([7732d49](https://github.com/umbraco/Umbraco.AI/commit/7732d495d2a64d2fbf2e0a70c87824d2f99f7863))
* **core:** Make streaming post-generate guardrails actually block/redact ([ba24444](https://github.com/umbraco/Umbraco.AI/commit/ba244442af8ab116c32ec8c086ff12dcf2d9396f))
* **core:** Normalize JsonElement content-tool values before they reach FromEditor ([2db9178](https://github.com/umbraco/Umbraco.AI/commit/2db91788435c394a02b4acdb54d53734cf53995b)), closes [#408](https://github.com/umbraco/Umbraco.AI/issues/408)
* **core:** Record a streamed call as failed when it ends on a provider error ([9d4f29c](https://github.com/umbraco/Umbraco.AI/commit/9d4f29ced538ad1e9ea4b0ed67c8106aaf5ae975))
* **core:** Reject removing a block-grid block nested in an area ([dddf2ee](https://github.com/umbraco/Umbraco.AI/commit/dddf2ee1ad2b2a5f195e3ff74cb6fff894ee3939)), closes [#397](https://github.com/umbraco/Umbraco.AI/issues/397)
* **core:** Resolve media UDIs in the media resolver ([6c94fbc](https://github.com/umbraco/Umbraco.AI/commit/6c94fbce0d1a04e92190b836f802b42f4ea6ecae))
* **core:** RichTextPropertyValueHandler used the wrong blocks layout key ([cce36f0](https://github.com/umbraco/Umbraco.AI/commit/cce36f071661438680b72e830d510a06f4c6eae7))
* **core:** Run audit-log cleanup hourly so stale Running entries clear sooner ([7734aef](https://github.com/umbraco/Umbraco.AI/commit/7734aef5274900fea972ad8b94f0c86114f06e5f))
* **core:** Skip the blocking file-extraction path when there's no HttpContext ([17bae4e](https://github.com/umbraco/Umbraco.AI/commit/17bae4ee3917f9399db2b9ad8b34bf56a7459cd1)), closes [#340](https://github.com/umbraco/Umbraco.AI/issues/340)
* **core:** Source the media context extraction gate from the real file, not its display name ([44eb568](https://github.com/umbraco/Umbraco.AI/commit/44eb56879c6853f2d2dca520adc34b1f50f57d0c))
* **core:** Stop negated test graders turning grader errors into passes ([ff20d72](https://github.com/umbraco/Umbraco.AI/commit/ff20d722e97b55c4c5f164477a0aed1460e3c101)), closes [#429](https://github.com/umbraco/Umbraco.AI/issues/429)
* **core:** Stop the media context path resolving files and transcribing audio needlessly ([ed2a35f](https://github.com/umbraco/Umbraco.AI/commit/ed2a35f8ebafde940582fc8dd64a20a4d6e9af27))
* **core:** Stop untyped tools leaking a boolean-schema 'args' property ([e8a4b07](https://github.com/umbraco/Umbraco.AI/commit/e8a4b07a54dff96027381cc30783d0161ba0b128))
* **core:** Strip BOM and add extension-based MIME fallback for file attachments ([346c597](https://github.com/umbraco/Umbraco.AI/commit/346c597b07f50854fbe3e6dddc11c77cfc876646))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([edadf41](https://github.com/umbraco/Umbraco.AI/commit/edadf41d9a20c38d16cbda44336a57d99edc0d4c))

### refactor

* **core,agent:** Replace async runtime-context plumbing with a sync file-extraction path ([c76c8ce](https://github.com/umbraco/Umbraco.AI/commit/c76c8ced9b46a65a715415bf1641c147ac4d0440))
* **core:** Add async entity-formatting dispatch alongside the sync one ([afe64fb](https://github.com/umbraco/Umbraco.AI/commit/afe64fb19e2361e23781402d220a212cf61addae))
* **core:** Add async runtime-context contributor pipeline alongside the sync one ([6fdfe5a](https://github.com/umbraco/Umbraco.AI/commit/6fdfe5a719b278c0e72bb8c43e2c5c41d2ee3c01))
* **core:** Extract shared file-processing truncation constant ([5541271](https://github.com/umbraco/Umbraco.AI/commit/5541271337976458c88b03f0f9a0b62b056ce8ad))
* **core:** Wire SerializedEntityContributor to the async formatting path ([6f08b63](https://github.com/umbraco/Umbraco.AI/commit/6f08b6370221cb7d8668ebf3aa9f07ed8112e10f))
* **frontend,agent-ui,prompt:** Share one disclosure notice component ([ea2d0ba](https://github.com/umbraco/Umbraco.AI/commit/ea2d0babcd96f49c4e589bed282b240315cfbe67))

## [18.4.0-rc.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.4.0-rc.3...Umbraco.AI@18.4.0-rc.4) (2026-09-16)

### feat

* **core:** Separate audit log message blocks with clear headers and spacing ([8cf4359](https://github.com/umbraco/Umbraco.AI/commit/8cf435990afd3c740b59456f8fe32f8151cf95b3)), closes [umbraco/Umbraco.AI#382](https://github.com/umbraco/Umbraco.AI/issues/382)

### fix

* **core:** Disable the block entity adapter in the Copilot context selector ([35c9b2c](https://github.com/umbraco/Umbraco.AI/commit/35c9b2c9bc0c98b59cd876d1052f6caa471810cf)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)

## [18.4.0-rc.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.4.0-rc.2...Umbraco.AI@18.4.0-rc.3) (2026-09-10)

### fix

* **core:** Actually fix block labels in the Copilot context selector ([ec0045b](https://github.com/umbraco/Umbraco.AI/commit/ec0045b8c545d4b06e25d1eac4d335b2be5c4bf4)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)
* **core:** Contribute the entity the user actually selected, not the last-detected one ([6ded4e3](https://github.com/umbraco/Umbraco.AI/commit/6ded4e316a949a68b991d1a4507a21410961b034))
* **core:** Ensure an Umbraco context exists for content read tools ([175a952](https://github.com/umbraco/Umbraco.AI/commit/175a9529db730730b1c8fb06fca9a138198c2504))
* **core:** Give each block its own label in the Copilot context selector ([ad0c77d](https://github.com/umbraco/Umbraco.AI/commit/ad0c77d1e4cbe5c68f1c26088d819f06342e254f))
* **core:** Let get_umbraco_content enrich from Automate automations too ([388ccd5](https://github.com/umbraco/Umbraco.AI/commit/388ccd5c626e26b0ef448df2a60c13294aa42d3a))
* **core:** Make set/add/clear/remove/move content-value tools patch instead of wiping properties ([edaca4b](https://github.com/umbraco/Umbraco.AI/commit/edaca4be93a5fde19d7ee6c8dadcd3603ccb27dc))
* **core:** Turn on throwOnError so a failed request always shows a notification ([e5fd37f](https://github.com/umbraco/Umbraco.AI/commit/e5fd37f82cc7764bcaa979b9c9b20821213d682d)), closes [#334](https://github.com/umbraco/Umbraco.AI/issues/334)
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([5e43987](https://github.com/umbraco/Umbraco.AI/commit/5e43987702f7e4f0cc3c3518b3be9cb7bfa1518e))

## [18.4.0-rc.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.4.0-rc.1...Umbraco.AI@18.4.0-rc.2) (2026-08-21)

### fix

* **core:** Make update_umbraco_content patch instead of silently wiping properties ([395e811](https://github.com/umbraco/Umbraco.AI/commit/395e811352032480e9c62c2995c6ca76181c9bdd))
* **core:** Resolve the parent's name in create_umbraco_content/media descriptions ([c67badc](https://github.com/umbraco/Umbraco.AI/commit/c67badc7df04136d335d79a782439abd3292dc1d))

## [18.4.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.3.0...Umbraco.AI@18.4.0-rc.1) (2026-08-11)

## [18.3.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.3.4...Umbraco.AI@18.3.5) (2026-09-24)

### fix

* **core,agent,copilot:** Add missing tool and surface translations ([c242b61](https://github.com/umbraco/Umbraco.AI/commit/c242b6122f43d61c41297ef6896a3efa971884de)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core:** Disable the block entity adapter in the Copilot context selector ([29bb1f1](https://github.com/umbraco/Umbraco.AI/commit/29bb1f124d4ff5d953b7df17449243066581b1c3)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)
* **core:** Fall back to tool/scope names when no localization key exists ([dfc423e](https://github.com/umbraco/Umbraco.AI/commit/dfc423e6d47050b8b1b17e0634381833f0b41a44)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core:** Make streaming post-generate guardrails actually block/redact ([ba24444](https://github.com/umbraco/Umbraco.AI/commit/ba244442af8ab116c32ec8c086ff12dcf2d9396f))
* **core:** Reject removing a block-grid block nested in an area ([dddf2ee](https://github.com/umbraco/Umbraco.AI/commit/dddf2ee1ad2b2a5f195e3ff74cb6fff894ee3939)), closes [#397](https://github.com/umbraco/Umbraco.AI/issues/397)
* **core:** RichTextPropertyValueHandler used the wrong blocks layout key ([cce36f0](https://github.com/umbraco/Umbraco.AI/commit/cce36f071661438680b72e830d510a06f4c6eae7))
* **core:** Stop untyped tools leaking a boolean-schema 'args' property ([e8a4b07](https://github.com/umbraco/Umbraco.AI/commit/e8a4b07a54dff96027381cc30783d0161ba0b128))

## [18.3.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.3.3...Umbraco.AI@18.3.4) (2026-09-10)

### fix

* **core:** Actually fix block labels in the Copilot context selector ([5e8be5f](https://github.com/umbraco/Umbraco.AI/commit/5e8be5fcaa51a6ded8ce200fc50ab6bae01983cd)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)

## [18.3.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.3.1...Umbraco.AI@18.3.3) (2026-09-10)

### feat

* **core:** Allow text and Office file extensions through the Umbraco media resolver ([5445137](https://github.com/umbraco/Umbraco.AI/commit/54451374f781004e23d315f84813d522c347fb36))
* **core:** Extract file content when a Media entity is the active Copilot context ([5c604d6](https://github.com/umbraco/Umbraco.AI/commit/5c604d643358d890e7eec264ee1db78b7d66c035))
* **core:** Extract text from plain-text file attachments (csv, txt, md) ([ac97ee2](https://github.com/umbraco/Umbraco.AI/commit/ac97ee2b79afe7e39870b6125403ad8aca7f9528))

### fix

* **agent,core:** Make client-ready dual-reachable to fix hanging agent-load promise ([635e5f2](https://github.com/umbraco/Umbraco.AI/commit/635e5f24ed8f28a9042ae9c121ed40602d99d015))
* **core,agent:** Turn on throwOnError so a failed request always shows a notification ([ff9cb17](https://github.com/umbraco/Umbraco.AI/commit/ff9cb17b4bec6515ce23a26d71f61e9510550543))
* **core:** Contribute the entity the user actually selected, not the last-detected one ([2e52410](https://github.com/umbraco/Umbraco.AI/commit/2e52410e077c15ae0633b9970442a76e2443bfa5))
* **core:** Ensure an Umbraco context exists for content read tools ([1e3c64c](https://github.com/umbraco/Umbraco.AI/commit/1e3c64cf842c96dd359f675cc837e6b96c2840d4))
* **core:** Fall back to metadata-only context when file extraction throws ([5746230](https://github.com/umbraco/Umbraco.AI/commit/5746230f93465cb1f8c261f4c8e671921e129056))
* **core:** Give each block its own label in the Copilot context selector ([d53b1e7](https://github.com/umbraco/Umbraco.AI/commit/d53b1e7145d8bf8bbe8dd66da513e9c8ca48cbdd))
* **core:** Skip the blocking file-extraction path when there's no HttpContext ([17bae4e](https://github.com/umbraco/Umbraco.AI/commit/17bae4ee3917f9399db2b9ad8b34bf56a7459cd1)), closes [#340](https://github.com/umbraco/Umbraco.AI/issues/340)
* **core:** Source the media context extraction gate from the real file, not its display name ([44eb568](https://github.com/umbraco/Umbraco.AI/commit/44eb56879c6853f2d2dca520adc34b1f50f57d0c))
* **core:** Stop the media context path resolving files and transcribing audio needlessly ([ed2a35f](https://github.com/umbraco/Umbraco.AI/commit/ed2a35f8ebafde940582fc8dd64a20a4d6e9af27))
* **core:** Strip BOM and add extension-based MIME fallback for file attachments ([346c597](https://github.com/umbraco/Umbraco.AI/commit/346c597b07f50854fbe3e6dddc11c77cfc876646))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([edadf41](https://github.com/umbraco/Umbraco.AI/commit/edadf41d9a20c38d16cbda44336a57d99edc0d4c))

## [18.3.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.3.0...Umbraco.AI@18.3.1) (2026-08-17)

### fix

* **core,agent,prompt,copilot:** Stop leaking internal components into the shared entry file (#325) ([0d176e7](https://github.com/umbraco/Umbraco.AI/commit/0d176e779e6e440a9831466b841dc10954d9e8b7)), closes [#325](https://github.com/umbraco/Umbraco.AI/issues/325) [#324](https://github.com/umbraco/Umbraco.AI/issues/324)

### ⚠ BREAKING CHANGE

* **core,frontend,openai:** `AIImageGenerationProfileSettings.Quality` and `.Style` are removed, along
with their
API model properties and editor fields. Quality and Style now live under the provider's own
settings
on the profile editor. Values stored under the old shape are ignored and need re-entering
there.
Image generation is experimental — gated by `UMBRACOAI_IMAGEGEN` and the
`Umbraco:AI:Experimental:ImageGeneration` flag — so this ships without an obsolete shim.

No data migration: the target keys belong to a provider's schema, and a core migration
writing
provider-specific keys would put vendor knowledge in core, which is the coupling this whole
design

### feat

* **core,copilot-workspace:** Mark readonly picker rows with a no-entry hint ([7384a8f](https://github.com/umbraco/Umbraco.AI/commit/7384a8f6a4ffa892de2169d54b211d62f5f3a100))
* **core,copilot-workspace:** Show project and conversation context as one list ([f5f0480](https://github.com/umbraco/Umbraco.AI/commit/f5f0480a354e1fb3d5befa894b8c92b538838c92))
* **core:** Add ad-hoc resource resolver seam (S3) ([fa8f250](https://github.com/umbraco/Umbraco.AI/commit/fa8f25096cc99ebdd2fe79ea08e50767f6cf28db))
* **core:** Add compact display mode to the resource list ([28f913c](https://github.com/umbraco/Umbraco.AI/commit/28f913c3bb12aa13ea4b53f4a9575719cb517e77))
* **core:** Add File (project-knowledge) resource type ([6ce8e32](https://github.com/umbraco/Umbraco.AI/commit/6ce8e3208e8d4b5187529194bde30a4f93b1586d))
* **core:** Add permission-respecting CmsContent resource type ([24ddc86](https://github.com/umbraco/Umbraco.AI/commit/24ddc8627aa8b0bd33a496b4f2b7851ae2c0d91c)), closes [#6](https://github.com/umbraco/Umbraco.AI/issues/6)
* **core:** Rework context resource types with Content + Media pickers and shared serialization ([2b74577](https://github.com/umbraco/Umbraco.AI/commit/2b74577c60ba77880d7474ccdb794290b21f6270))
* **core:** Show injection-mode tag in compact resource list rows ([70beb58](https://github.com/umbraco/Umbraco.AI/commit/70beb589e3830e4d6e5d94004f5aea1874d1152a))
* **openai,agent,core:** Run OpenAI statelessly when caller manages chat history ([db1b689](https://github.com/umbraco/Umbraco.AI/commit/db1b689d86cd14ce62dbed3f1f3e5c48ce86854a))

### fix

* **core,agent:** Pass the real filename to file processing handlers ([ed64bfa](https://github.com/umbraco/Umbraco.AI/commit/ed64bfafd824d4f6dfaf446d50bd8a5b36a188c5)), closes [#304](https://github.com/umbraco/Umbraco.AI/issues/304)
* **core,copilot-workspace:** Stop the workspace store refetching its own write ([c35c82e](https://github.com/umbraco/Umbraco.AI/commit/c35c82ede17017d0574e0ceee02ac06440ae3549))
* **core,copilot:** Persist contextual copilot history by keying on the reactive entity unique ([530c015](https://github.com/umbraco/Umbraco.AI/commit/530c0154f30db645577df004a0d1e820d893ba94))
* **core:** Don't require AI section access for property value operations (#309) ([9f578de](https://github.com/umbraco/Umbraco.AI/commit/9f578dee1fe6bfedf10df90f29211c13b57f3885)), closes [#309](https://github.com/umbraco/Umbraco.AI/issues/309) [#306](https://github.com/umbraco/Umbraco.AI/issues/306)

### refactor

* **core,agent,copilot-workspace:** Render entity pickers as flat rows ([601fadb](https://github.com/umbraco/Umbraco.AI/commit/601fadb0b33aeb9c27fbde4b774bd000e0e4f5a6))

## [18.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.1.1...Umbraco.AI@18.2.0) (2026-07-27)

### feat

* Add embeddable knowledge sets for LLM integration (#252) ([9d09825](https://github.com/umbraco/Umbraco.AI/commit/9d0982525b7f1336a736755f01b5b3564fb2c9fa)), closes [#252](https://github.com/umbraco/Umbraco.AI/issues/252)
* **core,prompt:** Simplified property value transformers for AI Prompt generation ([ed20823](https://github.com/umbraco/Umbraco.AI/commit/ed20823c0071f8acef63bf1ef495a7f6c773fc5a)), closes [#249](https://github.com/umbraco/Umbraco.AI/issues/249)

## [18.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.1.0...Umbraco.AI@18.1.1) (2026-07-13)

### fix

* **core:** Differentiate AI transport failure messages ([2f4d98a](https://github.com/umbraco/Umbraco.AI/commit/2f4d98a1d72af0ff5309a2ebc24e7474c5d002c1)), closes [#240](https://github.com/umbraco/Umbraco.AI/issues/240)

## [18.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@18.0.0...Umbraco.AI@18.1.0) (2026-07-06)

### feat

* **core:** Add capability-agnostic IAIOperationTracker ([05709b8](https://github.com/umbraco/Umbraco.AI/commit/05709b872a01f8b596fb03283dafed2eb7393db8))
* **imagegeneration:** Add experimental image generation capability ([26ae394](https://github.com/umbraco/Umbraco.AI/commit/26ae3948de8cecc3e9409aa058add2176ceba391)), closes [#206](https://github.com/umbraco/Umbraco.AI/issues/206) [#195](https://github.com/umbraco/Umbraco.AI/issues/195)

### fix

* **api,deps:** Regenerate OpenAPI clients and reconcile hey-api version ([1bd31c9](https://github.com/umbraco/Umbraco.AI/commit/1bd31c96f3799c5b844d1f662b58018e9f2bd0e1)), closes [#216](https://github.com/umbraco/Umbraco.AI/issues/216) [#217](https://github.com/umbraco/Umbraco.AI/issues/217)
* **api:** Honor JSON converters in OpenAPI schema generation ([8dab290](https://github.com/umbraco/Umbraco.AI/commit/8dab290c66da23fb87b6d3d1f50ab111b3193fac)), closes [dotnet/aspnetcore#66340](https://github.com/dotnet/aspnetcore/issues/66340) [#209](https://github.com/umbraco/Umbraco.AI/issues/209)
* **core:** Read embedding audit metadata from the runtime context ([a0a6cac](https://github.com/umbraco/Umbraco.AI/commit/a0a6cac0de59d1d6c53f21f3ae8d8397d7a21aa2))
* **core:** Record usage for token-less and failed operations across all capabilities ([5516736](https://github.com/umbraco/Umbraco.AI/commit/55167368ed71c5f44b7499cc2319060e10bbbe0d))
* **imagegeneration:** Don't require an alias for GetSupportedModelsAsync ([308db0a](https://github.com/umbraco/Umbraco.AI/commit/308db0a965e2ae760cafe3da1e151d23d14ec6f9))
* **ui:** Give analytics breakdown table breathing room from card edges ([9fb5312](https://github.com/umbraco/Umbraco.AI/commit/9fb53129cf2fa34f413ab8f6996b82d952b2c457))

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.0.0...Umbraco.AI@18.0.0) (2026-06-25)

### feat

* **api:** Preserve v17 polymorphic schema names in OpenAPI document ([fd60d45](https://github.com/umbraco/Umbraco.AI/commit/fd60d45b03b133f0f732295c2452b0f536143758)), closes [dotnet/aspnetcore#58332](https://github.com/dotnet/aspnetcore/issues/58332)
* **frontend:** Tag property editors and icons with v18 search keywords ([a1e6308](https://github.com/umbraco/Umbraco.AI/commit/a1e630800082d87a7e9b98d7edb201d52eb87c5f))

### fix

* **agent,frontend:** Split agent-type condition alias into its own module ([54dde74](https://github.com/umbraco/Umbraco.AI/commit/54dde74565ac72ffa8da6737d127b9813c245030))
* **api:** Drop incorrect register-once guard from WithUmbracoAIManagementApi ([a36ceee](https://github.com/umbraco/Umbraco.AI/commit/a36ceee32cb5a4fb2c57e7053718bc754d9ce665))
* **core:** Suppress execution-context flow for recurring hosted services ([842a4f6](https://github.com/umbraco/Umbraco.AI/commit/842a4f6def1e2e9f603e5f10144c2c34c2b3760a)), closes [#22331](https://github.com/umbraco/Umbraco.AI/issues/22331)
* **frontend:** Restore collection-action create buttons under v18 ([d7e2928](https://github.com/umbraco/Umbraco.AI/commit/d7e2928f9029d9baf634a370cc712f77a766a727)), closes [#21974](https://github.com/umbraco/Umbraco.AI/issues/21974)

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.14.0...Umbraco.AI@17.0.0) (2026-06-22)

### feat

* **core,agent,prompt,search:** Use dedicated connection for custom AI connection strings ([ca01d98](https://github.com/umbraco/Umbraco.AI/commit/ca01d98c4c76b471c736a47659cfcab99a3733bd)), closes [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)
* **core,agent:** Track extension point adoption with system/custom classification ([4029503](https://github.com/umbraco/Umbraco.AI/commit/402950308b2e5f1d717eeb48fdcaefbe9f4aa337))
* **core,agent:** Track per-surface agent counts for surface adoption ([76a762d](https://github.com/umbraco/Umbraco.AI/commit/76a762d3829763ea908968897aa5dda7f4761257))
* **core,prompt,agent:** Add usage-by-feature telemetry and generic extension sweep ([df287c7](https://github.com/umbraco/Umbraco.AI/commit/df287c7d9767ccc6273a78a256ac3244a1ac9b7c))
* **core:** Add tests feature adoption to usage telemetry ([8be697d](https://github.com/umbraco/Umbraco.AI/commit/8be697d62fc12bfde1df1ed9135e9f7e27e618f4))
* **core:** Add usage telemetry provider for CMS telemetry report ([a4b6eeb](https://github.com/umbraco/Umbraco.AI/commit/a4b6eebfbe4c10709e8898eabdccc9c35f19226c))
* **core:** Drop model family tracking from usage telemetry ([7af6040](https://github.com/umbraco/Umbraco.AI/commit/7af60407277f5cebf5aa3dc8aa9131a70798783a))
* **core:** Track context picker adoption funnel in usage telemetry ([0bd4ff7](https://github.com/umbraco/Umbraco.AI/commit/0bd4ff7db8aac15ad20b59334de19adc794577e3))
* **core:** Track guardrail evaluators and test graders in usage telemetry ([72b7cca](https://github.com/umbraco/Umbraco.AI/commit/72b7cca363fc8f563c04a910e91b324f3ee07326))

### fix

* **core,agent:** Restrict system extension classification to Umbraco.AI assemblies ([87d66b3](https://github.com/umbraco/Umbraco.AI/commit/87d66b35b29cbccd687f30bae88e4aa45a6d7d70))
* **core:** bind multimodal chat contentParts via $type discriminator ([76fb9b1](https://github.com/umbraco/Umbraco.AI/commit/76fb9b143e8099d516a1c7c11e789ccd25cc92ef))
* **core:** return 422 for guardrail-blocked chat completions instead of 500 ([78da79d](https://github.com/umbraco/Umbraco.AI/commit/78da79d0b9113a73545ef326b6ceb72382814e89))
* **frontend:** Dispatch reload events from delete actions ([e183814](https://github.com/umbraco/Umbraco.AI/commit/e1838141c49bd57fa3984e6a4f6c8172febe335a))
* **frontend:** Reload collection once after delete to prevent stale rows ([012982c](https://github.com/umbraco/Umbraco.AI/commit/012982c9889505ba8408d4209f4bd7673b8dc4d8))
* **providers, agent, anthropic:** Classify provider errors for friendly chat messages ([8f71209](https://github.com/umbraco/Umbraco.AI/commit/8f712099ca3479774e7d011152ed93276642e8dd)), closes [#174](https://github.com/umbraco/Umbraco.AI/issues/174) [#174](https://github.com/umbraco/Umbraco.AI/issues/174)
* **providers, agent, anthropic:** Route error classification through per-provider client decorators ([3c9b8d6](https://github.com/umbraco/Umbraco.AI/commit/3c9b8d655e87219927e33dee921e057392fd13e7)), closes [#174](https://github.com/umbraco/Umbraco.AI/issues/174)

## [1.14.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.13.0...Umbraco.AI@1.14.0) (2026-06-04)

### ⚠ BREAKING CHANGE

* **core:** $ configuration references are now default-deny. References
outside Umbraco:AI:Secrets / Umbraco:AI:Variables (e.g. $OpenAI:ApiKey) no
longer resolve. Move the values under those sections or add the prefix to
Umbraco:AI:AllowedConfigurationKeyPrefixes in app settings.

### feat

* **core:** Add default-deny allow-list for $ configuration references ([e813373](https://github.com/umbraco/Umbraco.AI/commit/e8133738a3e3e34139d0a03f833b4c595b500c6d))

### fix

* **core:** Support literal $ in editable-model settings via $$ escape ([26adf6e](https://github.com/umbraco/Umbraco.AI/commit/26adf6ef0d6e2c9c058d559448faa10c5f751490))
* **settings:** Route editable models through the editable model service ([979f384](https://github.com/umbraco/Umbraco.AI/commit/979f384b22bd631b1741c6ba4b862b401a130725))

## [1.13.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.12.0...Umbraco.AI@1.13.0) (2026-06-01)

### ⚠ BREAKING CHANGE

* **speechtotext:** IAIFileProcessingHandler.CanHandle(string) is now
CanHandleAsync(string, CancellationToken) so handler eligibility can depend on runtime
state (e.g. whether a default profile is configured), not just the MIME type.

### feat

* **speechtotext:** Transcribe uploaded audio files via the file-processing pipeline ([e3bccff](https://github.com/umbraco/Umbraco.AI/commit/e3bccff9a3392f5b002f4930967240f3c8417b2d))

## [1.12.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.11.0...Umbraco.AI@1.12.0) (2026-05-20)

### feat

* **core:** Expose AI section alias via public `Constants.Sections.AI` for cross-package consumers ([3378338](https://github.com/umbraco/Umbraco.AI/commit/3378338c818699ca6d919b14fe36ad636498f48f))
* **core:** Add `MediaKey` to `AIMediaContent` to enable per-node authorization of resolved media references ([3378338](https://github.com/umbraco/Umbraco.AI/commit/3378338c818699ca6d919b14fe36ad636498f48f))

## [1.11.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.10.1...Umbraco.AI@1.11.0) (2026-05-14)

### feat

* **core,copilot,deps:** Add schema-aware property tooling for agents ([418847a](https://github.com/umbraco/Umbraco.AI/commit/418847a118dbd15a290906f4cc6dd95d7a95a61a))
* **core:** Add first-party property value handlers ([68e18f9](https://github.com/umbraco/Umbraco.AI/commit/68e18f9948819c0339469a29962d34700955f1f2))
* **core:** Add property value dispatcher and handler contract ([3c9868c](https://github.com/umbraco/Umbraco.AI/commit/3c9868c5dbfef97db5eb52334f639383863effc1))
* **core:** Add save and publish to entity adapter contract ([ba42260](https://github.com/umbraco/Umbraco.AI/commit/ba422602e74fa459b3250bbcc18c4e7d136a3d84))
* **core:** Enrich block list/grid schemas with allowed element types ([99f7987](https://github.com/umbraco/Umbraco.AI/commit/99f7987b4cda82f390cbaab9c8473258def8db37))
* **core:** Expose property value operation endpoint ([804ba48](https://github.com/umbraco/Umbraco.AI/commit/804ba489e102b609cd61e1da35328edfb448bcc5))
* **core:** Localize entity-save and entity-publish scope labels ([3ed3c9b](https://github.com/umbraco/Umbraco.AI/commit/3ed3c9baeb6757154756751040d875edf6e1684a))
* **core:** Normalize ISO 8601 date values for the date-time editor ([4ef2dff](https://github.com/umbraco/Umbraco.AI/commit/4ef2dffcc841857d50cb693ddf886fdc33bebe62))

### fix

* **chat:** Register UsageDetails to UsageModel mapper ([fc5caf2](https://github.com/umbraco/Umbraco.AI/commit/fc5caf2d12f0c0565e53d185dc95f30066c59b01)), closes [#155](https://github.com/umbraco/Umbraco.AI/issues/155)
* **core:** Accept GUID input on get_content_type_schema and survive cache throws ([f2ecf67](https://github.com/umbraco/Umbraco.AI/commit/f2ecf673f6a13c8ca5dd545f295085ca15f93640))
* **core:** Deep-clone inner element-type schemas before attaching to enrichment tree ([5f24939](https://github.com/umbraco/Umbraco.AI/commit/5f24939716ec597f4b64085ed651247db9db0ff2))
* **core:** Guard prepareValueForEditor against pre-built block values ([0a8b175](https://github.com/umbraco/Umbraco.AI/commit/0a8b175f56424c07ea15741ca86ab7891b423b46))
* **core:** Refresh MediaPicker3 thumbnails after AI-driven value changes ([f9d26b8](https://github.com/umbraco/Umbraco.AI/commit/f9d26b8ecd669e2d9b7ebfffa9c3bd925b4c7e04))
* **core:** Register property value preparer manifests in the root bundle ([4dfeb15](https://github.com/umbraco/Umbraco.AI/commit/4dfeb152aa01adc9fea83d773f79a652736d25b1))
* **core:** Surface tool exceptions instead of opaque '[unknown:ErrorContent]' ([35489ce](https://github.com/umbraco/Umbraco.AI/commit/35489ceab0e0a93ec395a2f3f77761ac0c02fbce))
* **core:** Walk block items safely in published-value tool formatter ([e200e58](https://github.com/umbraco/Umbraco.AI/commit/e200e58a7e7ea739ede9208372a0e8224c3f545b))

### Internal

* Bump `Microsoft.Extensions.AI` minimum to 10.6.0.

## [1.10.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.10.0...Umbraco.AI@1.10.1) (2026-05-06)

### fix

* **core:** Handle Umbraco slider {from,to} object shape in double config fields ([a368263](https://github.com/umbraco/Umbraco.AI/commit/a3682631e8b5ff36e57da07ce182bd91b8378ceb)), closes [#146](https://github.com/umbraco/Umbraco.AI/issues/146)
* **core:** Honour active variant in prompt template variables on multi-variant documents ([d334c68](https://github.com/umbraco/Umbraco.AI/commit/d334c688c946bffe6db62dfe4920e2e0423a82ec))
* **frontend:** Avoid duplicate grader message and run validation across tabs ([be4215c](https://github.com/umbraco/Umbraco.AI/commit/be4215c478e26edef610f6de41e717f74648fb3d))
* **frontend:** Open variation editor modal via route registration ([38ef6f5](https://github.com/umbraco/Umbraco.AI/commit/38ef6f522b0d04bb0293e2c948fba051fbc8c566)), closes [#125](https://github.com/umbraco/Umbraco.AI/issues/125)
* **frontend:** Surface grader validation errors in test workspace ([0abbb69](https://github.com/umbraco/Umbraco.AI/commit/0abbb69e993a5fb87f8042f128e9043a8dc965d3))
* **frontend:** Use localization key prefix for grader validation message ([8329da5](https://github.com/umbraco/Umbraco.AI/commit/8329da53d48e7a117e9b136c8c79cd1377ae775a))

## [1.10.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.9.0...Umbraco.AI@1.10.0) (2026-04-30)

### feat

* **chat:** Add WithTools to AIChatBuilder for registered tool IDs ([6c2fe0e](https://github.com/umbraco/Umbraco.AI/commit/6c2fe0e7028f059162c57996f1f959d77a49f33b))
* **chat,agent,core:** Add With/Set Contexts and Guardrails on inline builders ([2e0c446](https://github.com/umbraco/Umbraco.AI/commit/2e0c446eacbb0bb14c836792322e10abdf152b87))

### fix

* **core:** Match Run button look to row actions ([d7d3445](https://github.com/umbraco/Umbraco.AI/commit/d7d3445d9ddbb4dd5e96f3ea01bbe0119a9b2913))
* **core:** Preserve null context overrides in test runs so profile contexts aren't suppressed ([c120f19](https://github.com/umbraco/Umbraco.AI/commit/c120f19942a036a2fe1c1e31633b361393480289))
* **core:** Prevent ambient scope leak from producer thread into background task queue worker ([52a2354](https://github.com/umbraco/Umbraco.AI/commit/52a2354436ca9f3b5dfa874ea68bef4b0dcedb3a))
* **core:** Show progress on test run button in collection view ([64a6f84](https://github.com/umbraco/Umbraco.AI/commit/64a6f841bf6d6ea9b7471f12efd1f5fc0916ad94))
* **core,agent,prompt:** Bind default response interceptors with silent 401 refresh on generated clients ([dd529ab](https://github.com/umbraco/Umbraco.AI/commit/dd529abae106c813ce8fe41c9b93792571e80517))
* **core,deps:** Provide entity context for actions bundle and bump CMS minimum to 17.3.0 ([342d3e1](https://github.com/umbraco/Umbraco.AI/commit/342d3e1ff10bf9e22be17b5c441a030e0327d4ab))

## [1.9.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.8.0...Umbraco.AI@1.9.0) (2026-04-16)

### feat

* **core:** Route-register mock entity editor modal for block grid support (#125) ([232284a](https://github.com/umbraco/Umbraco.AI/commit/232284ab9a879a433a69ab0037d71a742a4829d4)), closes [#125](https://github.com/umbraco/Umbraco.AI/issues/125)
* **core,prompt:** Add element context for blocks in prompt execution ([d7684bf](https://github.com/umbraco/Umbraco.AI/commit/d7684bf92a8ab3f5049d4aa9ffea8ace76580080))
* **core,prompt:** Image crop syntax + auto-downscale for AI prompts (#123) ([4e6f8c3](https://github.com/umbraco/Umbraco.AI/commit/4e6f8c3f1138074904dbf17cbe4569118589280f)), closes [#123](https://github.com/umbraco/Umbraco.AI/issues/123) [umbraco/Umbraco.AI#122](https://github.com/umbraco/Umbraco.AI/issues/122)
* **core:** Add frontend media entity adapter ([1bc2927](https://github.com/umbraco/Umbraco.AI/commit/1bc29277098c3f17a4c2e8494514a80b293b94d8))

### fix

* **core,prompt,agent,search:** Fix EF Core migrations failing on startup ([51069e9](https://github.com/umbraco/Umbraco.AI/commit/51069e955c96c4dba4b6cd43aa3634e7d5d5f930)), closes [#121](https://github.com/umbraco/Umbraco.AI/issues/121)
* **core:** Fix ContentContextResolver not resolving in backoffice API requests ([d9a948c](https://github.com/umbraco/Umbraco.AI/commit/d9a948c9ad93885a9b33898cb572153776f58cdd))
* **core:** Flatten typed tool args schema for Gemini compatibility ([c0407ab](https://github.com/umbraco/Umbraco.AI/commit/c0407ab8a1b9ab2cb46f26a564c10abf26a09b38))
* **core:** Make entity name optional in serialized entity contributors ([70d016e](https://github.com/umbraco/Umbraco.AI/commit/70d016ea38cf832bb1dfa81a15c5ee8e4c4b0613))
* **core:** Normalize legacy System.Data.SqlClient provider name ([f173790](https://github.com/umbraco/Umbraco.AI/commit/f1737901b8dd7d8abd6b65049b9acf3bc3150a05))

## [1.8.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.7.0...Umbraco.AI@1.8.0) (2026-04-08)

* Add custom connection string and per-product migrations history table (#117) ([237e545](https://github.com/umbraco/Umbraco.AI/commit/237e54568f6297a62d9649732735cfd248d25ca9)), closes [#117](https://github.com/umbraco/Umbraco.AI/issues/117) [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)
* Add structured output support for chat and agents (#118) ([48f68d2](https://github.com/umbraco/Umbraco.AI/commit/48f68d29ff15bf6c80ce261fcd7037ddf9d513b4)), closes [#118](https://github.com/umbraco/Umbraco.AI/issues/118)

### feat

* **core,agent:** Add speech-to-text management API endpoint ([d92c550](https://github.com/umbraco/Umbraco.AI/commit/d92c550c4b62bcabb8c4a3aab24304827f759a3d))
* **core,embedding,speechtotext,frontend:** Standardize public API surface ([1d51516](https://github.com/umbraco/Umbraco.AI/commit/1d5151626ef5eb329f465a3b508776e5d310f07d))
* **core,prompt,anthropic:** Add structured output via M.E.AI and fix prompt display ([d267d2d](https://github.com/umbraco/Umbraco.AI/commit/d267d2d8cbcd6c7e9d42efb6e8ae32092e5582f1))
* **core:** Add default speech-to-text profile to settings UI ([39a24c0](https://github.com/umbraco/Umbraco.AI/commit/39a24c092ec6697273328d639e66d812e9d393e5))
* **core:** Add middleware pipeline for speech-to-text clients ([34460de](https://github.com/umbraco/Umbraco.AI/commit/34460de7826c64da4197b71f8558cb615f6a4555))
* **core:** Add SpeechToText capability abstractions ([733993a](https://github.com/umbraco/Umbraco.AI/commit/733993aecfa6c42133a3f6aba5aa581f171acab9))
* **core:** Add SpeechToText service, factory, middleware, and DI wiring ([b87461d](https://github.com/umbraco/Umbraco.AI/commit/b87461d01b25d82c6e1ecf83e9dc9bb1393c496a))
* **core:** Add STT profile settings to frontend type mapper and editor ([b294df0](https://github.com/umbraco/Umbraco.AI/commit/b294df072bee76c3ee1cf4f108bb18dba1cc2756))
* **core:** Add Tiptap Dictate toolbar button and shared SpeechToTextRecorder ([b8f5741](https://github.com/umbraco/Umbraco.AI/commit/b8f57414f31dcb711f9cf285f31904c0bd24d68c))
* **speechtotext,frontend:** Add UaiSpeechToTextController and standardize public API ([ae163dd](https://github.com/umbraco/Umbraco.AI/commit/ae163dd6ab41c69f3050d0715152a82097258073))
* **speechtotext:** Add builder API for inline speech-to-text with full observability ([50446bb](https://github.com/umbraco/Umbraco.AI/commit/50446bb935d57c06917c3addccc356bf57df7ac5))

### fix

* **api,core:** Preserve UTC DateTimeKind when serializing persisted datetimes ([31226f0](https://github.com/umbraco/Umbraco.AI/commit/31226f0c79b6136770d821a4a98fe6ebef9a10b3)), closes [#108](https://github.com/umbraco/Umbraco.AI/issues/108)
* **core:** Add ScopedProfileSpeechToTextClient for runtime context and hide empty audit fields ([4d94b2f](https://github.com/umbraco/Umbraco.AI/commit/4d94b2f9eb2fdf6d6d20144340865453569be3cd))
* **core:** Remove [FromForm] on IFormFile to fix Swashbuckle generation ([7ed2ef8](https://github.com/umbraco/Umbraco.AI/commit/7ed2ef897f6597894beeecfcb975a4e0ce2e93a7))
* **core:** Use temp FileStream for S2T to preserve audio format ([01af542](https://github.com/umbraco/Umbraco.AI/commit/01af542569ea5ce60b24164a94a8ce6c6093f00c))
* **embedding:** Add ScopedProfileEmbeddingGenerator for runtime context metadata ([40b3f53](https://github.com/umbraco/Umbraco.AI/commit/40b3f53c58adda3ae6cd12841599a640ac4c662c))
* **frontend:** Align embeddings API naming with chat and speech-to-text ([55373c4](https://github.com/umbraco/Umbraco.AI/commit/55373c48434d20edb18131f1d2ce8e9ffa5789be))
* **frontend:** Pass host to UaiAudioRecorder in voice button ([417691b](https://github.com/umbraco/Umbraco.AI/commit/417691b79bd66fbcd1f73dcf53f9d81bf7e34cee))
* **speechtotext,copilot:** Stop recording when copilot drawer closes ([194f01d](https://github.com/umbraco/Umbraco.AI/commit/194f01d4d493b07463f9a7becc880273b05be9d4))
* **speechtotext:** Auto-cancel recording when host is destroyed ([b4eeb5d](https://github.com/umbraco/Umbraco.AI/commit/b4eeb5d7b48812fee4648344510f9dfc31bb5572))
* **speechtotext:** Cancel recording when host element becomes hidden ([ca53dd0](https://github.com/umbraco/Umbraco.AI/commit/ca53dd0403e8f46dc4cc2e388878ac20c66dcb66))
* **speechtotext:** Detect off-screen elements via bounding rect ([1e4ef2d](https://github.com/umbraco/Umbraco.AI/commit/1e4ef2dfb20e8f3025fa920bb4d80aee3153faba))
* **speechtotext:** Restore disconnectedCallback to cancel recording on DOM removal ([6c9baf6](https://github.com/umbraco/Umbraco.AI/commit/6c9baf65c3fa090618b900dc8433412fdadf8f29))
* **speechtotext:** Skip initial IntersectionObserver callback ([8f7a777](https://github.com/umbraco/Umbraco.AI/commit/8f7a77762b4b87d5f5c073152f64dae1bbde4882))
* **speechtotext:** Use checkVisibility() instead of IntersectionObserver ([81b1666](https://github.com/umbraco/Umbraco.AI/commit/81b1666c0032dddbc2bae4f07af918b63c3ee201))

## [1.7.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.6.0...Umbraco.AI@1.7.0) (2026-03-26)

### feat

* **core,agent:** Add alias-based WithProfile and WithGuardrails to inline builders ([ff75a6d](https://github.com/umbraco/Umbraco.AI/commit/ff75a6db612e7dc153824a0764fccd7ee9e2db23))
* **core,agent:** Add ChatOptions override support for inline executions ([abf7557](https://github.com/umbraco/Umbraco.AI/commit/abf75570cebe641f01e02fbeb04f13941551fcde))
* **core:** Add AsPassThrough to inline chat builder ([f8e90d0](https://github.com/umbraco/Umbraco.AI/commit/f8e90d0dcbde1c90158039f99995a3e5b3fc5bf2))
* **core:** Add element type support to PropertyValueFormatter ([1b1788e](https://github.com/umbraco/Umbraco.AI/commit/1b1788efadb90565b023828be396c26edb58bb6f))
* **core:** Add get_content_by_route tool using IDocumentUrlService ([d7abbef](https://github.com/umbraco/Umbraco.AI/commit/d7abbef2d62805c05069ee6f59a74e257727ff5f))
* **core:** Add inline chat builder with notifications and telemetry ([95cd1a8](https://github.com/umbraco/Umbraco.AI/commit/95cd1a87100f4c348ba88c398c94d7eeb63e8f5e))
* **core:** Add read tools for copilot content access ([1473b3b](https://github.com/umbraco/Umbraco.AI/commit/1473b3b68d75713ebf4e961c7ac2f9994b95f97f))
* **core:** Improve search relevance with field boosting and phrase matching ([d8880ba](https://github.com/umbraco/Umbraco.AI/commit/d8880ba1c6b70500364086d9090157ae9a6f4138))
* **search,core:** Add Umbraco.AI.Search semantic vector search package ([dfffb84](https://github.com/umbraco/Umbraco.AI/commit/dfffb848d41449639a965da8cfde833c8c426b50))

### fix

* **core:** Distinguish IPublishedContent from IPublishedElement in formatter ([9b4bf60](https://github.com/umbraco/Umbraco.AI/commit/9b4bf600268186164176f0b78f221cb0b136d7c7))
* **core:** Filter search results by user start node permissions ([7881163](https://github.com/umbraco/Umbraco.AI/commit/788116398a1060b82e8b0eed201c2ad32ddf793c))
* **core:** Reuse existing runtime context scope in inline chat API ([6c021f4](https://github.com/umbraco/Umbraco.AI/commit/6c021f4984da3e9e7cea9760aba26d8f750e111b))

## [1.6.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.5.0...Umbraco.AI@1.6.0) (2026-03-16)

### feat

* **core,agent,agent-deploy:** Generalize guardrail evaluators and promote GuardrailIds to agent level ([8371869](https://github.com/umbraco/Umbraco.AI/commit/8371869be6d3d84d8f2451f111d7086dc07e4aa9))
* **core,agent:** Add classifier chat profile setting for agent routing ([c416145](https://github.com/umbraco/Umbraco.AI/commit/c41614519de91374fcb84a26f1dea269825c17e4))
* **core,deploy:** Add guardrail Deploy support across all Deploy projects ([0527502](https://github.com/umbraco/Umbraco.AI/commit/052750206e2cecf613c686688c6d879edfd4fcf3))
* **core,deploy:** Add guardrail persistence, notifications, versioning, and tests ([c08f9ff](https://github.com/umbraco/Umbraco.AI/commit/c08f9ffd6eb6b5ec77e7e09d214d4cef40857326))
* **core,prompt,agent:** Add Governance tab to profile, prompt, and agent workspaces ([9983fdd](https://github.com/umbraco/Umbraco.AI/commit/9983fddf3f06b796230f263774ad25660d71307a))
* **core,prompt,agent:** Add guardrail integrations for Prompt, Agent, and Tests ([b3a9b04](https://github.com/umbraco/Umbraco.AI/commit/b3a9b045d5d2e33d2da3de5bc2bf4843911d15c1))
* **core,prompt,agent:** Show guardrail name in evaluation results and support delete by alias ([ff4cf0b](https://github.com/umbraco/Umbraco.AI/commit/ff4cf0bcab19e2ebd949080023b3e741dbd9c0c3))
* **core:** Add Blocked status for guardrail-blocked audit logs ([40d1032](https://github.com/umbraco/Umbraco.AI/commit/40d1032d71ddb132f81b909eed27802616ec2f27))
* **core:** Add guardrail test grader ([43e455d](https://github.com/umbraco/Umbraco.AI/commit/43e455dc187c8eeca3d35ae31676c2dfdb90c433))
* **core:** Add OpenTelemetry tracing and metrics support ([37a8164](https://github.com/umbraco/Umbraco.AI/commit/37a81641a25692313ed3b4248a282179e2221c99))
* **core:** Add Redact action and IAIGuardrailRedactable interface for guardrail evaluators ([86d5e11](https://github.com/umbraco/Umbraco.AI/commit/86d5e1125ec5bcb0817aae80ce25cc64101419b5))
* **core:** Add response guardrails system for AI safety enforcement ([bdcffc4](https://github.com/umbraco/Umbraco.AI/commit/bdcffc4e2fe4bf8d4db72f879bb1bb12f082a3ae))
* **core:** Implement redaction logic in guardrail chat client middleware ([afafa97](https://github.com/umbraco/Umbraco.AI/commit/afafa97fde53169fa161c20cfdb2ae3c3f061584))
* **core:** Log warning when guardrail rules flag content ([5452bf6](https://github.com/umbraco/Umbraco.AI/commit/5452bf65856e350b57a573ec1e85792cc5305030))
* **frontend:** Add guardrails UI feature with CRUD, rules editor, and profile integration ([04f573e](https://github.com/umbraco/Umbraco.AI/commit/04f573e30ce74082f5535e41658ee1b885ae9004))
* **ui:** Add Redact option to guardrail rule configuration UI ([db7ae70](https://github.com/umbraco/Umbraco.AI/commit/db7ae704b923a348356651b29927062446f6061d))

### fix

* **core,agent,prompt:** Fix SQLite migration NullReferenceException in Development mode ([44306b9](https://github.com/umbraco/Umbraco.AI/commit/44306b9abc7bbe1846c7b3e5a88d2487f2b9c549))
* **core,prompt,agent,copilot:** Add white-space nowrap to all uui-tag elements ([e4e9c04](https://github.com/umbraco/Umbraco.AI/commit/e4e9c04e3cbe7eb1c8782c20915032081d421f55))
* **core,prompt,agent:** Fix UI labels, noResults localization key, and regenerate API clients ([dde99b2](https://github.com/umbraco/Umbraco.AI/commit/dde99b2770c675afc8b7979a3b737f06558bdaee))

### refactor

* **core,agent,prompt:** Move ConfigureDatabaseProvider to DbContext classes ([6f086dd](https://github.com/umbraco/Umbraco.AI/commit/6f086dd17b4aedb9be0f7594e0fe40aa50ca03d8))
* **core,agent,prompt:** Remove redundant DataDirectory resolution from migration handlers ([b089bf1](https://github.com/umbraco/Umbraco.AI/commit/b089bf1b7e8da0eeaf9b2904c9cf2ca656342324))
* **core,agent,prompt:** Simplify migration handler fix and correct root cause diagnosis ([c2dc3ec](https://github.com/umbraco/Umbraco.AI/commit/c2dc3ec43f99911a61e9e3737427e5ad6ffc62b7))
* **core:** Extract shared Activity enrichment into AIActivityEnricher ([af5a90b](https://github.com/umbraco/Umbraco.AI/commit/af5a90bee2cec37866eba4dc0104a214f6c825ee))
* **core:** Remove Enabled flag from AIGuardrailRule ([3e633c2](https://github.com/umbraco/Umbraco.AI/commit/3e633c2613bc6df29a0ba4308fde366ecc1c80de))
* **core:** Rename IAIGuardrailRedactable to IAIRedactableGuardrail ([6f32635](https://github.com/umbraco/Umbraco.AI/commit/6f32635f45f42bf1fddc3be5d0a2666d815a48f1))
* **core:** Rename IAIRedactableGuardrail to IAIRedactableGuardrailEvaluator ([b2a8b4f](https://github.com/umbraco/Umbraco.AI/commit/b2a8b4f24f50411fb4a10b4a095b1018edbde989))
* **core:** Rename RedactableMatch to RedactionCandidate ([93daddb](https://github.com/umbraco/Umbraco.AI/commit/93daddb6c295134359f44f1dbfbe00f178ba0f37))
* **frontend:** Replace hand-written guardrail API with generated SDK service ([57a0dde](https://github.com/umbraco/Umbraco.AI/commit/57a0dde1359d85174962b1eeb49c4bbec670b725))
* **ui:** Reorder settings to show Classifier Chat Profile before Default Embedding Profile ([0037408](https://github.com/umbraco/Umbraco.AI/commit/00374082c243a4f2fef792c4af16115134b63180))
* **ui:** Reorganize section sidebar into Configuration and Monitoring groups ([e7a4169](https://github.com/umbraco/Umbraco.AI/commit/e7a41697e66b53cc314c814dc37c61978c91b311))

## [1.5.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.4.1...Umbraco.AI@1.5.0) (2026-03-12)

### feat

* **core:** Add block entity adapter for Block List/Grid support (#87) ([58c2e71](https://github.com/umbraco/Umbraco.AI/commit/58c2e71e258dd1eeb8ca16932956db357ad27736)), closes [#87](https://github.com/umbraco/Umbraco.AI/issues/87) [#38](https://github.com/umbraco/Umbraco.AI/issues/38)
* **api:** Add remaining test run and discovery endpoints ([b3bac67](https://github.com/umbraco/Umbraco.AI/commit/b3bac671ba2893be8d0499903f1ae0b1f63e11e3))
* **api:** Add Test Management API foundation ([abdf178](https://github.com/umbraco/Umbraco.AI/commit/abdf178ff17a045d8312fdb1119f59bbf5f2a404))
* **api:** Add test run management API endpoints ([19279c5](https://github.com/umbraco/Umbraco.AI/commit/19279c5551e7b60899ddba19ee475fc564054403))
* **api:** Complete Test Management API implementation ([4d11217](https://github.com/umbraco/Umbraco.AI/commit/4d11217fe8e8547cbdb4b97de1166a9bb897507c))
* **core,frontend:** Add baseline setting and comparison UI for test runs ([18ba901](https://github.com/umbraco/Umbraco.AI/commit/18ba901ef9d9463f3acf9126cd245fb93d4a5c49))
* **core,frontend:** Add IsBaseline to run API and fix baseline action in global view ([ff8b4a7](https://github.com/umbraco/Umbraco.AI/commit/ff8b4a7207fdf8db277365d8755a2b92e5105686))
* **core,frontend:** Add mock entity editor extension point and CMS editor ([4a6cd9d](https://github.com/umbraco/Umbraco.AI/commit/4a6cd9d1b95478f5fe80a5a33c1afacc0a9c7d98))
* **core,frontend:** Add profile picker property editor and refine graders ([e28253d](https://github.com/umbraco/Umbraco.AI/commit/e28253df0bc2e4b7de0ef1f7dcf3ff65a06ec6d2))
* **core,frontend:** Enrich grader results with name, type, and metadata ([0a93598](https://github.com/umbraco/Umbraco.AI/commit/0a93598b8a1254ed8bf1856fbec044e7198d1cbc))
* **core:** Add AI Testing domain models ([e7f379f](https://github.com/umbraco/Umbraco.AI/commit/e7f379f3cde75b80bc0b318feb7f13d1796e4874))
* **core:** Add AI Testing persistence layer ([6cce34c](https://github.com/umbraco/Umbraco.AI/commit/6cce34c8683c91220e40a2b2d9ec54f2f80c0cae))
* **core:** Add AI Testing pluggability infrastructure ([77204f3](https://github.com/umbraco/Umbraco.AI/commit/77204f3fb097b040aba75226a429d222911a940a))
* **core:** Add autoSubmit option to item picker modal ([0dc09ac](https://github.com/umbraco/Umbraco.AI/commit/0dc09ac8ce8de26bd44ae62586466eac9cb5b0fd))
* **core:** Add batch execution endpoints for tests ([a95dc96](https://github.com/umbraco/Umbraco.AI/commit/a95dc965f28e5fbdca002e6ea0121601f2570591))
* **core:** Add built-in test graders for AI Testing ([bd146f7](https://github.com/umbraco/Umbraco.AI/commit/bd146f7ea8347d5d89198251889ac01fc0fbc987))
* **core:** Add collection and bulk actions for tests ([cfef40b](https://github.com/umbraco/Umbraco.AI/commit/cfef40bc4376b795f705021f6738e36dad915542))
* **core:** Add entity versioning support for AITest ([f6a19d7](https://github.com/umbraco/Umbraco.AI/commit/f6a19d75f86e4f7d2976df9e01ee1c0000882413))
* **core:** Add entity-types and sub-types API for test mock editing ([3d18c30](https://github.com/umbraco/Umbraco.AI/commit/3d18c30371d2ca321baf484a88b14aeb94dd98a0))
* **core:** Add execution and variation comparison API endpoints ([8c37bb4](https://github.com/umbraco/Umbraco.AI/commit/8c37bb46df1e1f7765a48ad5a81f21e7074d1c39))
* **core:** Add mock entity context support for test features ([f31038a](https://github.com/umbraco/Umbraco.AI/commit/f31038a3263122a116f84dd7a9a2989a49606d5e))
* **core:** Add reusable grader config builder component ([6b52e49](https://github.com/umbraco/Umbraco.AI/commit/6b52e49a61660a7481130e0aaa27f3395c87d03d))
* **core:** Add test feature entity picker infrastructure ([26e3273](https://github.com/umbraco/Umbraco.AI/commit/26e327371e0b45d4b5330121a131e894eb7ba5b4))
* **core:** Add test framework database migrations ([84438ef](https://github.com/umbraco/Umbraco.AI/commit/84438ef172ffc2b6447375bfe50228dc68b33c41))
* **core:** Add test navigation system and workspace infrastructure ([dedc668](https://github.com/umbraco/Umbraco.AI/commit/dedc6680e942591c954bba91e3952efef7cea02d))
* **core:** Add test run service for run management and comparison ([41da0b9](https://github.com/umbraco/Umbraco.AI/commit/41da0b9780643665ed62f3a020e956a0f0740202))
* **core:** Add test run transcript API and tabbed detail modal ([abbfc25](https://github.com/umbraco/Umbraco.AI/commit/abbfc2521336ae63dab83bd0c1ddc0e8fc72ca60))
* **core:** Add test service layer for AI Testing ([ef85cc4](https://github.com/umbraco/Umbraco.AI/commit/ef85cc4569646a6d8300aaa293b1e9c1b01faf27))
* **core:** Add test variation domain models ([1934767](https://github.com/umbraco/Umbraco.AI/commit/19347671b2eb576c6cad9f78e27977cc72bc819a))
* **core:** Add test variation persistence, API models, and migrations ([cddb5dd](https://github.com/umbraco/Umbraco.AI/commit/cddb5ddfb0e855e828f5a4e7c0d3e3ec560127e6))
* **core:** Add variation-aware test execution and result aggregation ([3771c1e](https://github.com/umbraco/Umbraco.AI/commit/3771c1e6dde0441a304be2fb20df311f96abf25e))
* **core:** Implement multi-run execution with pass@k metrics ([acc9894](https://github.com/umbraco/Umbraco.AI/commit/acc9894a8feebb0c03f927d6612e52c015c24dfe))
* **core:** Improve test case editor layout and organization ([3a8ad81](https://github.com/umbraco/Umbraco.AI/commit/3a8ad8197a8cbf892d4583f3d72a055d13a98f3b))
* **core:** Integrate test feature entity picker into test workspace ([678f7fa](https://github.com/umbraco/Umbraco.AI/commit/678f7facd19cf92aa76806e12959bd233ed26193))
* **core:** Keep grader picker open when editing config ([4251ba4](https://github.com/umbraco/Umbraco.AI/commit/4251ba494188039a03e7d0b46401365058f75197))
* **core:** Make TestFeatureId init-only on AITest with UI feature selection ([61af760](https://github.com/umbraco/Umbraco.AI/commit/61af76064ed675117263ad39a5537235ab41906f))
* **core:** Use model editor with schema for test case configuration ([17fc0e5](https://github.com/umbraco/Umbraco.AI/commit/17fc0e5475c43b29fd2f1ee88fc056981936b3b4))
* **frontend,prompt:** Add entity picker and entity property picker editors ([1a78156](https://github.com/umbraco/Umbraco.AI/commit/1a78156823a4292243994aaf8904d234876c80ff))
* **frontend:** Add AI Tests workspace UI components ([bca84a6](https://github.com/umbraco/Umbraco.AI/commit/bca84a6e07aa9faddf7d78724ca6eb2f24b9c61c))
* **frontend:** Add delete entity action to test run collection rows ([27e5e58](https://github.com/umbraco/Umbraco.AI/commit/27e5e5852036b5e16c5da94adeea7e96dc686d6e))
* **frontend:** Add execution grouping to test run table ([a619da0](https://github.com/umbraco/Umbraco.AI/commit/a619da045abb98172faf4404302c8aa36ff94fc9))
* **frontend:** Add execution summary modal with metrics comparison ([1698d80](https://github.com/umbraco/Umbraco.AI/commit/1698d80152a2ef99d79e8b394a5c16380c451703))
* **frontend:** Add Info workspace view to test entity ([4b9cc57](https://github.com/umbraco/Umbraco.AI/commit/4b9cc57f44c5aaee1b796e6ceccba0ee078aa15f))
* **frontend:** Add JSON editor button to mock entity summary card ([5279fb0](https://github.com/umbraco/Umbraco.AI/commit/5279fb0d12571bb6c56d35299481b6aa25d7061c))
* **frontend:** Add run button to test workspace editor ([ceebd11](https://github.com/umbraco/Umbraco.AI/commit/ceebd11e8940531f7a3126dffbd8adeafbf24a8d))
* **frontend:** Add search filter to test runs collection view ([30a503d](https://github.com/umbraco/Umbraco.AI/commit/30a503d6e9ea0a9690a68f45d2cdc348dc00d4ad))
* **frontend:** Add test run UI infrastructure ([5e77c61](https://github.com/umbraco/Umbraco.AI/commit/5e77c61e87d85f6cc7eb41bb0dc8f46c88e738d7))
* **frontend:** Add test variations UI with configuration tab and variation builder ([f549303](https://github.com/umbraco/Umbraco.AI/commit/f549303e4fb31a694761217c9ce356d38e118179))
* **frontend:** Add TestEntityContext composite property editor ([5a626b2](https://github.com/umbraco/Umbraco.AI/commit/5a626b2bdcc9764da8ca526fc7df8a864304cfa9))
* **frontend:** Add View Details entity action for test runs ([09d7e11](https://github.com/umbraco/Umbraco.AI/commit/09d7e11914d8e39cde7530cf4bfd0031dfb9f3cb))
* **frontend:** Display Pass@K scores in test run views ([c7ae06e](https://github.com/umbraco/Umbraco.AI/commit/c7ae06efc79e6d620d04f17f27a772ecaf552bbf))
* **frontend:** Show best variation indicator in execution summary ([206e320](https://github.com/umbraco/Umbraco.AI/commit/206e320b0245b97a106230f0dee9e4c7459b4c34))
* TipTap AI prompt integration with selection support (#86) ([e0c3f24](https://github.com/umbraco/Umbraco.AI/commit/e0c3f24f9f9d95497a3d71c61ecc7f8b59e08453)), closes [#86](https://github.com/umbraco/Umbraco.AI/issues/86)

### fix

* **core,agent:** Resolve build errors after dev merge ([75ff4c1](https://github.com/umbraco/Umbraco.AI/commit/75ff4c1e33b0e9cc844aa643613adc975c27b6ae))
* **core,deploy-prompt,deploy-agent:** Fix failing unit tests ([a0efc8b](https://github.com/umbraco/Umbraco.AI/commit/a0efc8b9c2d12d2021a022050f097e254f97bf3e))
* **core,frontend:** Add baselineRunId to test run response for comparison panel ([0084795](https://github.com/umbraco/Umbraco.AI/commit/0084795af05719d046aba8ba80bbd986565f43f6))
* **core,frontend:** Update frontend for strong type API changes ([0d38b75](https://github.com/umbraco/Umbraco.AI/commit/0d38b752c6fdbe0bfb1b7e66bf96d4d58b40bbf5))
* **core,openai,anthropic,google,microsoft-foundry:** Fix graders and update provider packages ([087a132](https://github.com/umbraco/Umbraco.AI/commit/087a1327d18412e64502c0ac780a8b4b2343cbec))
* **core,prompt,agent:** Fix test feature config deserialization and transcript accuracy ([a0205c4](https://github.com/umbraco/Umbraco.AI/commit/a0205c4e9e0631e3857f6168e4318514fc947228))
* **core,prompt,agent:** Fix test feature repository matching ([6481cbf](https://github.com/umbraco/Umbraco.AI/commit/6481cbf6ca689465aaf58b924403932ede9d3258))
* **core:** Add createScaffold method to test detail repository ([da0d37d](https://github.com/umbraco/Umbraco.AI/commit/da0d37d6279b81db1c13e19d9a4776ea56ee378f))
* **core:** Add null checks for modal manager in grader config builder ([8ea1dfd](https://github.com/umbraco/Umbraco.AI/commit/8ea1dfd0959bb1a497e7bc5339a897b3f9d197f5))
* **core:** Correct test workspace context token definition ([9a4e00a](https://github.com/umbraco/Umbraco.AI/commit/9a4e00a93e937bec53739bd715908f1ee593c1fd))
* **core:** Fix build errors from formatter-to-adapter migration ([73530af](https://github.com/umbraco/Umbraco.AI/commit/73530af9508465624fe708e290be887359dc87c0))
* **core:** Fix compilation errors after dev merge ([6767856](https://github.com/umbraco/Umbraco.AI/commit/6767856dece406c1e5fc7a102b4d8c82a5c657a7))
* **core:** Fix frontend TypeScript errors and template issues ([dab37de](https://github.com/umbraco/Umbraco.AI/commit/dab37de2c82d7c3ea5ed55756cc8e0c95212dcf8))
* **core:** Fix test feature mapper type resolution ([20edae9](https://github.com/umbraco/Umbraco.AI/commit/20edae94ba3ca32ca08a5519a7c5ca04c70d25b5))
* **core:** Merge composition containers and match blueprint layout ([6ac1fa6](https://github.com/umbraco/Umbraco.AI/commit/6ac1fa6fcc4f94bcd660b51a2737542c6fd5cdb1))
* **core:** Persist test transcript to database during test execution ([9c6634c](https://github.com/umbraco/Umbraco.AI/commit/9c6634c95ce10cfc705cf39cb1e34bd1c9771b86))
* **core:** Register test framework repository implementations ([4d30092](https://github.com/umbraco/Umbraco.AI/commit/4d30092214288a6b87d52099b2b21300ea8f7708))
* **core:** Register TestMapDefinition with Umbraco mapper ([3372e1a](https://github.com/umbraco/Umbraco.AI/commit/3372e1a55202b9e893d7308fabbf6061e3c17350))
* **core:** Remove editor element from workspace view manifests ([532b968](https://github.com/umbraco/Umbraco.AI/commit/532b9688a6b541d952259770d0e04d37171ad18e))
* **core:** Remove unused imports from test workspace editor ([a7d4025](https://github.com/umbraco/Umbraco.AI/commit/a7d4025a097d6d5fe43cc211e0e1c0645c29afe3))
* **core:** Resolve grader names from test config in run comparison ([72e2a87](https://github.com/umbraco/Umbraco.AI/commit/72e2a873f5d444d2fda9d3589ad7661757fe6e66))
* **core:** Set all required properties in UpdateTestRequestModel mapper factory ([d5daec1](https://github.com/umbraco/Umbraco.AI/commit/d5daec1482be2af224e850dc524283e362013820))
* **core:** Update all graders to use new AIField API ([6e7b58b](https://github.com/umbraco/Umbraco.AI/commit/6e7b58b596a87dd0a9b1738770cecfa93994da08))
* **core:** Use detail repository with observable pattern for test workspace ([c25c22f](https://github.com/umbraco/Umbraco.AI/commit/c25c22f5294e81c81c4701fb0c86e078f55d6138))
* **core:** Use explicit source type in mapper call ([e22649a](https://github.com/umbraco/Umbraco.AI/commit/e22649a12f0392e907af9f2b1301e833b088cfd1))
* **frontend:** Add clickable link on run text to open detail modal ([96dfe7e](https://github.com/umbraco/Umbraco.AI/commit/96dfe7e8a6d1bf4ecde34db1a8dc097c27805e5a))
* **frontend:** Add context picker to configuration tab and variation editor ([ff8017f](https://github.com/umbraco/Umbraco.AI/commit/ff8017f8cdfe5852f71cceacbb0036d44ff0b938))
* **frontend:** Add placeholder option to entity type picker ([db61704](https://github.com/umbraco/Umbraco.AI/commit/db61704230b0aab78aca11319fec6f18a2577250))
* **frontend:** Fix execution summary modal layout ([b60bcaa](https://github.com/umbraco/Umbraco.AI/commit/b60bcaa01c461c70609f80f43b95dc96b85a7380))
* **frontend:** Fix modal header and tab container overflow ([b2fac97](https://github.com/umbraco/Umbraco.AI/commit/b2fac97f4f1e704d7125c2c02a2e852ee79fab74))
* **frontend:** Fix model editor change handler in grader config ([1912e68](https://github.com/umbraco/Umbraco.AI/commit/1912e68709ea7079e8d9508cac187a2e59d1bcde))
* **frontend:** Fix sub-types not showing on initial load ([90bdb54](https://github.com/umbraco/Umbraco.AI/commit/90bdb54242cd9cf16c3ccd9801cdbd3f27698277))
* **frontend:** Fix sub-types not showing on initial load ([b7ffe72](https://github.com/umbraco/Umbraco.AI/commit/b7ffe72ca3fb07a24887699b294e46362d0cc56c))
* **frontend:** Fix uui-select usage and use uui-toggle for negate ([d1e4e64](https://github.com/umbraco/Umbraco.AI/commit/d1e4e6470f3e20b9275a8370617dfb44e0120143))
* **frontend:** Hide mock entity editor until selections are complete ([19cb83a](https://github.com/umbraco/Umbraco.AI/commit/19cb83a3744757043368a4c4a4b5b6aba95ce1fa))
* **frontend:** Improve grader summary to avoid name duplication ([9bf29d3](https://github.com/umbraco/Umbraco.AI/commit/9bf29d37bee13912b6b66e4754024158a67dde70))
* **frontend:** Keep grader type picker open when config editor is shown ([3aae25a](https://github.com/umbraco/Umbraco.AI/commit/3aae25ab7076e2a0e27d2428b35f5a37e2a02066))
* **frontend:** Move editor header into sticky area matching blueprint ([a2321a9](https://github.com/umbraco/Umbraco.AI/commit/a2321a96c9224eff8581b6d34b129482b829fee1))
* **frontend:** Polish test run table column order and detail modal ([38bff4c](https://github.com/umbraco/Umbraco.AI/commit/38bff4c8ae311392f87c5df8071d2d89335af0f3))
* **frontend:** Rebuild table items when baselineRunId changes ([219c891](https://github.com/umbraco/Umbraco.AI/commit/219c891b97b3db2f842ccd0aece129b4d62478cf))
* **frontend:** Refine execution column in test run table ([2fcc95c](https://github.com/umbraco/Umbraco.AI/commit/2fcc95cb33faf83255a276f04d90391c97569a7d))
* **frontend:** Refresh test run collection after test execution ([f6b0c20](https://github.com/umbraco/Umbraco.AI/commit/f6b0c20562e8fd856bc680bdc20d31568ef61b99))
* **frontend:** Remove border-radius from transcript message styling ([3ab0168](https://github.com/umbraco/Umbraco.AI/commit/3ab0168f2331ea0b78289453ceb24d25fb85b0c2))
* **frontend:** Restore default uui-box padding in execution summary ([aacdcbd](https://github.com/umbraco/Umbraco.AI/commit/aacdcbd52adce17b45a58c27a2ccfd3b47993eb1))
* **frontend:** Show full test ID in test run table view ([f26faa1](https://github.com/umbraco/Umbraco.AI/commit/f26faa116c29d1e2ea848fa81c440e47763ca8ed))
* **frontend:** Show trophy for all tied best variations ([485bc1f](https://github.com/umbraco/Umbraco.AI/commit/485bc1f03cd52740e36a539a57b2bf18a37a89ad))
* **frontend:** Show underline on run detail link ([42b8181](https://github.com/umbraco/Umbraco.AI/commit/42b818146dde0f20a2380a4318a2ae5c60cdf0e8))
* **frontend:** Simplify bulk delete confirm and refresh collection after delete ([79a1718](https://github.com/umbraco/Umbraco.AI/commit/79a1718dd218562b2c2cddb1fd73fc8a127eb959))
* **frontend:** Stop event propagation on run detail link click ([d4c3cfb](https://github.com/umbraco/Umbraco.AI/commit/d4c3cfb2bb06ee5062027c8f49b9e4f0bea2583b))
* **frontend:** Update test workspace Settings view configuration ([962a60e](https://github.com/umbraco/Umbraco.AI/commit/962a60e32a935efefa4d3a232d3e0be0e8ed036b))
* **frontend:** Use clickable Run ID link for run detail modal ([a7c636f](https://github.com/umbraco/Umbraco.AI/commit/a7c636fc1ceb56c40982b5dcc491a792b26b5841))
* **frontend:** Use generated SDK for entity-types API calls ([3ce31fb](https://github.com/umbraco/Umbraco.AI/commit/3ce31fb37fbdebc7559a7281b8ece000e3b95476))
* **frontend:** Use inline styles for table cell content ([29bdbac](https://github.com/umbraco/Umbraco.AI/commit/29bdbacd24a90f25cf3af2db8bf425a6cd1f10ba))
* **frontend:** Use partial update instead of full reload for set baseline action ([90d790e](https://github.com/umbraco/Umbraco.AI/commit/90d790e466167919ed0fb1f28e9b8d54a03f86bb))
* **frontend:** Use SDK TestsService for execution result endpoint ([93305db](https://github.com/umbraco/Umbraco.AI/commit/93305dbc1c7a1ceec6ff681204185c076b05810f))
* **frontend:** Use uui-box for test run detail sections ([838bbfb](https://github.com/umbraco/Umbraco.AI/commit/838bbfbf2478994477f3c99ed9af34d7b3024bec))

### perf

* **core:** Optimize test run service queries for better database performance ([68896ef](https://github.com/umbraco/Umbraco.AI/commit/68896ef33025e5dc8910c8cccadc90558aacebdc))

### refactor

* **core,agent,prompt:** Standardize pagination to use tuples ([a9eb52c](https://github.com/umbraco/Umbraco.AI/commit/a9eb52ca613a4ef0ecc6dd3cbede50f3ac53706d))
* **core,agent,prompt:** Use JsonElement for test case data ([dd5c2f0](https://github.com/umbraco/Umbraco.AI/commit/dd5c2f02be1c024bc1ad804c348edf080c47dcac))
* **core,api,frontend:** Migrate tests to unified AI section ([b801b02](https://github.com/umbraco/Umbraco.AI/commit/b801b02d805dff184cf1ebba0f7bdfc26907b010))
* **core,frontend:** Rename TestCase to TestFeatureConfig and integrate serializer ([67b1412](https://github.com/umbraco/Umbraco.AI/commit/67b14122d4fad7389e8447ce5eb41e37166c80c5))
* **core,prompt,agent:** Remove AITestCase wrapper class ([b0bbd33](https://github.com/umbraco/Umbraco.AI/commit/b0bbd33350d1aa24aac17d25c507beed292ec915))
* **core,prompt,agent:** Use strong types and consistent JSON serializer options ([e26d786](https://github.com/umbraco/Umbraco.AI/commit/e26d786a023862bdfca899bf7bc31374c2b1f63c))
* **core:** Align test framework with Profile/Connection patterns ([f9d28b8](https://github.com/umbraco/Umbraco.AI/commit/f9d28b8f21250d6ab12040b1883aaa142ca655c3))
* **core:** Align test workspace with connections workspace patterns ([832436c](https://github.com/umbraco/Umbraco.AI/commit/832436c73cf4425851cf2829eff9dbac88cf8b7e))
* **core:** Complete rewrite of test workspace editor to follow Umbraco patterns ([53e1c84](https://github.com/umbraco/Umbraco.AI/commit/53e1c849341fc0893d5bb910ff5c1b7434d22449))
* **core:** Decouple AIEditableModelResolver from AIProviderCollection ([17c9a40](https://github.com/umbraco/Umbraco.AI/commit/17c9a40cbb3742162b88958eeabe5af48bb9393b))
* **core:** Migrate test workspace to collection pattern ([6f590a4](https://github.com/umbraco/Umbraco.AI/commit/6f590a4e69cec725a1f4811f5a23475e814b65b8))
* **core:** Move graders to new scoring view ([6487000](https://github.com/umbraco/Umbraco.AI/commit/64870006b53a0696460a9e07e588c43afe1f8f55))
* **core:** Move picker to subdirectory for better organization ([b4a5bf0](https://github.com/umbraco/Umbraco.AI/commit/b4a5bf0f56220ac834153ad631f606a0804663ef))
* **core:** Move test tag management to info view ([eab419f](https://github.com/umbraco/Umbraco.AI/commit/eab419f18d9ed799392120e2156018f31357ad0e))
* **core:** Remove ContextIds from feature config base ([f7df663](https://github.com/umbraco/Umbraco.AI/commit/f7df6638fb9b475f71f62bb6027dc7a5c03ffb6e))
* **core:** Remove final unused repository methods (YAGNI cleanup) ([6ab6355](https://github.com/umbraco/Umbraco.AI/commit/6ab63555f2ad669e63577a0094374576934ed587))
* **core:** Remove manual createScaffold - use base class implementation ([2271461](https://github.com/umbraco/Umbraco.AI/commit/227146144731c80e2d85fa6013f2d2b8829d479c))
* **core:** Remove unused tag filtering methods and fix misleading API ([9ca7bb3](https://github.com/umbraco/Umbraco.AI/commit/9ca7bb35eb3fdaf14d036c2f2b7fa404bdf7c5e7))
* **core:** Rename AITestGrader to AITestGraderConfig ([2104192](https://github.com/umbraco/Umbraco.AI/commit/210419290e951077b2ceb66d50b0ef3f97feb8b4))
* **core:** Replace IAIEntityFormatter with IAIEntityAdapter ([ff10ab0](https://github.com/umbraco/Umbraco.AI/commit/ff10ab0177fa182a8790592845d0c9adc8068a80))
* **core:** Replace manual grader UI with reusable component ([cb81318](https://github.com/umbraco/Umbraco.AI/commit/cb81318689ffba83f843e0c9306045111d3197e3))
* **core:** Rewrite CMS mock entity editor with native property editors ([27769f0](https://github.com/umbraco/Umbraco.AI/commit/27769f014b298e845bc66a9d6f3a67f9d055b8ec))
* **core:** Standardize test terminology from IsEnabled to IsActive ([1b04185](https://github.com/umbraco/Umbraco.AI/commit/1b041858ecd741905899e4de0e5366b0a3900531))
* **core:** Update test collection create action to match connections pattern ([083553d](https://github.com/umbraco/Umbraco.AI/commit/083553d6b7fa87c656a2e366eab5c34139167ca2))
* **core:** Use full TestRun naming in service methods and parameters ([5b709d6](https://github.com/umbraco/Umbraco.AI/commit/5b709d631acba2e3bde4e28b928d32359975a4eb))
* **core:** Use hey-api client for grader API calls ([7d853cd](https://github.com/umbraco/Umbraco.AI/commit/7d853cde6a04cd07da49ec61e57ca4e386332f9f))
* **core:** Use private field for data source access in repository ([7d79c24](https://github.com/umbraco/Umbraco.AI/commit/7d79c24f37e7515c4bff3d7bad231fe4205b19d9))
* **core:** Use UmbracoMapper in UpdateTestController ([c349ee0](https://github.com/umbraco/Umbraco.AI/commit/c349ee0608c205fb47fc128c2a18cab98a3c276a))
* **frontend:** Decompose AITestRepository into specialized repositories ([68ebe4e](https://github.com/umbraco/Umbraco.AI/commit/68ebe4e1fd0eb637635557153b26038a84770f59))
* **frontend:** Delegate run button to entity action ([c6697a8](https://github.com/umbraco/Umbraco.AI/commit/c6697a8555f54d23beec08ff68691b05cb2252f4))
* **frontend:** Extract grader results into standalone components ([a2b0a67](https://github.com/umbraco/Umbraco.AI/commit/a2b0a674ba70e67218fa5d76eaeeb2e097688bcc))
* **frontend:** Extract test entity context into reusable component ([eef745e](https://github.com/umbraco/Umbraco.AI/commit/eef745eabe31417175f7d4618fe0afa6920d43ac))
* **frontend:** Flip execution summary table orientation ([de8b8f6](https://github.com/umbraco/Umbraco.AI/commit/de8b8f6559b47e9017aadab3a6d59741203e3620))
* **frontend:** Move baseline tag to modal header ([a813bbe](https://github.com/umbraco/Umbraco.AI/commit/a813bbe80192271afaa07b5eac54deec3431305a))
* **frontend:** Move test run components to components folder ([720ee3d](https://github.com/umbraco/Umbraco.AI/commit/720ee3d22c70e80f3f4b37b764ca514673fd414a))
* **frontend:** Remove debugger statements from test entity ([bba295a](https://github.com/umbraco/Umbraco.AI/commit/bba295a59ba03faa8818445021849f670443fe76))
* **frontend:** Rename variation components with test- prefix and ([87a9a8b](https://github.com/umbraco/Umbraco.AI/commit/87a9a8b589239362d67f5614432670af50059f70))
* **frontend:** Simplify test run table columns ([ec80ae3](https://github.com/umbraco/Umbraco.AI/commit/ec80ae3665980d67d04b5274c928114f3f0a2a59))
* **frontend:** Unify comparison summary into single panel ([15d7c72](https://github.com/umbraco/Umbraco.AI/commit/15d7c7202e8366ee780e0e344bea8a99f56103a9))
* **frontend:** Use trophy icon column for best variation ([a586eb9](https://github.com/umbraco/Umbraco.AI/commit/a586eb91af13bbf59cb5de94cc843837dd14ad80))
* **frontend:** Use umb-property-layout in grader config editor ([0c607c5](https://github.com/umbraco/Umbraco.AI/commit/0c607c52c960aa114413a80477bec761b9023fbf))
* **frontend:** Use uui-box for comparison summary and flag icon for baseline ([91bd0fd](https://github.com/umbraco/Umbraco.AI/commit/91bd0fd2559d7ecd3a8d3a3cfa1dfe5167fc9632))

## [1.4.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.4.0...Umbraco.AI@1.4.1) (2026-03-04)

### fix

* **core:** Use simple section alias for endpoint permissions ([bc8ef0b](https://github.com/umbraco/Umbraco.AI/commit/bc8ef0b8a4d8e8dd764a06deb9e1430d8dee59f6))

## [1.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.3.0...Umbraco.AI@1.4.0) (2026-03-04)

### feat

* **core:** Make capability client creation async ([5f14ce1](https://github.com/umbraco/Umbraco.AI/commit/5f14ce1893496aac6b314afd56ab0d23f7674cbd))

### fix

* **core:** Prevent ResolveModel from mutating typed settings objects ([7f83734](https://github.com/umbraco/Umbraco.AI/commit/7f83734d6bce74cec4024817fdbd6f12d1d3475a))
* **core:** Use direct DB access for admin group section assignment migration ([eb43f5d](https://github.com/umbraco/Umbraco.AI/commit/eb43f5d76de3e3b49a8154d89b1402dbdcce0a1c))
* **frontend:** Prevent tag text wrapping in context and profile pickers ([fa284e0](https://github.com/umbraco/Umbraco.AI/commit/fa284e0f8b99e4874de72fdfebb3c28d5fa49dd8))

## [1.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.2.0...Umbraco.AI@1.3.0) (2026-03-02)

### feat

* **core,deploy:** Add Deploy support for AISettings ([5b16415](https://github.com/umbraco/Umbraco.AI/commit/5b164152cee40ca7a2485a737417148f562c3d5a))
* **core:** Add concrete service connectors and notification handlers for Deploy ([38013de](https://github.com/umbraco/Umbraco.AI/commit/38013dedc350d38f7646c4cfa094a2370253583c))
* **core:** Add migration to grant Admin group access to AI section ([53efdc2](https://github.com/umbraco/Umbraco.AI/commit/53efdc27ef227573cea7307a917dddc27223d2a9))
* **core:** Add profile deletion protection for default settings ([8f93e8d](https://github.com/umbraco/Umbraco.AI/commit/8f93e8dd276efbd074eca06c2900d1aaf8618695))
* **core:** Add Saving and Deleting notifications for AISettings ([f7c210e](https://github.com/umbraco/Umbraco.AI/commit/f7c210e76123e8e4b82cbd1d8b1fce0424877650))
* **core:** Add Umbraco.AI.Deploy project structure and base classes ([0135286](https://github.com/umbraco/Umbraco.AI/commit/0135286a967332c8f9e99df28c45267adc72f447))
* **frontend:** Add entity actions support to container menu items ([11615bc](https://github.com/umbraco/Umbraco.AI/commit/11615bc0db73f437c7979749ed0a84943e26987a))

### fix

* **core,prompt,agent:** Fix compilation errors in Deploy packages ([3efbbb2](https://github.com/umbraco/Umbraco.AI/commit/3efbbb2cd780624419f9e069e5996f10494bd843))
* **core:** Allow connection alias to be updated on save ([130bceb](https://github.com/umbraco/Umbraco.AI/commit/130bcebc9f1cc99d09834289c101a8077cad2121)), closes [#75](https://github.com/umbraco/Umbraco.AI/issues/75)
* **core:** Fix raw string literal interpolation in LLMJudgeGrader ([20ca003](https://github.com/umbraco/Umbraco.AI/commit/20ca003464a614443c1e30059a4ba5fae32d2c68))
* **core:** Handle connection in-use check via AIConnectionDeletingNotification handler ([39dc1e9](https://github.com/umbraco/Umbraco.AI/commit/39dc1e914e3f2c05950e027e61ef10daaf4738f7)), closes [#76](https://github.com/umbraco/Umbraco.AI/issues/76)
* **core:** Prevent picker components from re-fetching on unchanged value ([07bd268](https://github.com/umbraco/Umbraco.AI/commit/07bd26888df6232646abcaac5d4ce6c4bfacca33)), closes [#70](https://github.com/umbraco/Umbraco.AI/issues/70)
* **core:** Reduce analytics aggregation log noise ([453fb42](https://github.com/umbraco/Umbraco.AI/commit/453fb42aca44282fff2d2f7f8af951510de3ea3c)), closes [#68](https://github.com/umbraco/Umbraco.AI/issues/68)
* **core:** Return ProblemDetails response when profile deletion is cancelled ([5e0a695](https://github.com/umbraco/Umbraco.AI/commit/5e0a695da48f8f6aa0bbe99d78fad5307cebe648))
* **core:** Update notification handler to use Umbraco.AI notification pattern ([fda4fd5](https://github.com/umbraco/Umbraco.AI/commit/fda4fd516a4807474ded2717752c728603675372))
* **frontend:** Show error toast notifications on delete failures ([ef6073d](https://github.com/umbraco/Umbraco.AI/commit/ef6073d389e13c6b7ded14b2dd3ce117353a904d))

### refactor

* **core,deploy:** Introduce IAIEntity interface to reduce boilerplate ([7b08de1](https://github.com/umbraco/Umbraco.AI/commit/7b08de15fb3faca38a2137902f6b2b2e263fc987))
* **core,deploy:** Remove deletion notifications for AISettings ([674c893](https://github.com/umbraco/Umbraco.AI/commit/674c89385b2079f9e564f7cc3f05bf579d5b2cdf))
* **core:** Rename ByConnection to WithConnection ([bf64267](https://github.com/umbraco/Umbraco.AI/commit/bf64267c052d10cc44afd38ad3b10e0e7b405a0a))

## [1.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.1.0...Umbraco.AI@1.2.0) (2026-02-17)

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

* **frontend:** UaiSerializedEntity structure changed for entity adapters

Changes:
- UaiSerializedEntity now has data field instead of contentType and properties
- Mark UaiSerializedProperty as deprecated (kept for reference)
- Update document adapter to nest structure inside data field:
  Before: { entityType, contentType, properties[] }
  After: { entityType, data: { contentType, properties[] } }

Allows third-party adapters to use domain-appropriate JSON structures
instead of being forced into rigid property arrays.
* **core:** AISerializedEntity.Properties replaced with Data field

Changes:
- AISerializedEntity now uses JsonElement Data instead of Properties collection
- Remove ContentType from top level (moved to data field)
- Mark AISerializedProperty as obsolete (kept for reference)
- Refactor AIEntityContextHelper to use formatter collection
- Update SerializedEntityContributor to check for data field
- BuildContextDictionary extracts data from JsonElement structure
- FormatForLlm delegates to entity-type-specific formatters

Adapters must now nest data inside the data field:
Before: { entityType, contentType, properties[] }
After: { entityType, data: { contentType, properties[] } }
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


* hide/show model property depending on loadingModels ([1c68091](https://github.com/umbraco/Umbraco.AI/commit/1c68091778d63a68888c667ec7c4b1ef6e2a232c))
* removing wrapper class from div ([1cf1ece](https://github.com/umbraco/Umbraco.AI/commit/1cf1ece58f3e3974a70f6cd75d5b836a70dfb06d))
* duplicated validation messages fix for model property ([ac0245e](https://github.com/umbraco/Umbraco.AI/commit/ac0245e9ffdf9ac8a340b441df399e5923f791fd))

### feat

* **agent,core:** Register surface context contributor at startup level ([ef7a576](https://github.com/umbraco/Umbraco.AI/commit/ef7a5769f465d479a0de241f29a431a14b8aefc4))
* **core,agent:** Add runtime context-based tool filtering to agent factory ([8f8c5ef](https://github.com/umbraco/Umbraco.AI/commit/8f8c5ef0bb7cd925f4ae9202e890771323296138))
* **core,agent:** Add section context and tool metadata to LLM ([c56e727](https://github.com/umbraco/Umbraco.AI/commit/c56e727fa0113540ef32c9cdab5c591f548605b2))
* **core,copilot:** Add manifest-driven request context contributor system ([ec3f985](https://github.com/umbraco/Umbraco.AI/commit/ec3f98503ed98b96e86f3a6c78f9320922eccb3b))
* **core,frontend:** Add Group property to AIField for visual field grouping ([16ec4bc](https://github.com/umbraco/Umbraco.AI/commit/16ec4bc503a2d5913eadb40b185ef4d597c11acb))
* **core,frontend:** Make model editor default group configurable ([ba16b58](https://github.com/umbraco/Umbraco.AI/commit/ba16b58170883e8e1848386e81cb9bd7e494f73d))
* **core,prompt,agent:** Add persistent menu highlighting for entity containers ([dd9cf3a](https://github.com/umbraco/Umbraco.AI/commit/dd9cf3a6aac91278a8003befc5c7719e4c0e7fd9))
* **core:** Add "Select All" checkbox to tool scope permissions ([0488e63](https://github.com/umbraco/Umbraco.AI/commit/0488e630c6192d0b31cb8adf8fa6db4744337f21))
* **core:** Add AIConnection and AIContext lifecycle notifications ([00176af](https://github.com/umbraco/Umbraco.AI/commit/00176afb445c1feba5b73fbf52f8fe9d6eda39ad))
* **core:** Add AIProfile lifecycle notifications ([7846fd6](https://github.com/umbraco/Umbraco.AI/commit/7846fd69f7253f73ccaf1ef6de1bfc721b5e8a10))
* **core:** Add base notification classes for entity lifecycle events ([e6fb38a](https://github.com/umbraco/Umbraco.AI/commit/e6fb38ad9465263f7c38d204d46de1fd0a80310a))
* **core:** Add entity formatter infrastructure ([3e3a09c](https://github.com/umbraco/Umbraco.AI/commit/3e3a09c5b60e276961c45843809e00a6df0236d5))
* **core:** Add ForEntityTypes to tool scopes for context filtering ([2cb9939](https://github.com/umbraco/Umbraco.AI/commit/2cb993961a97bf952532cabaa0afb77fad477a81))
* **core:** Add group labels for provider settings UI ([9809df5](https://github.com/umbraco/Umbraco.AI/commit/9809df51366c1bd642b6fb37c910306a8a0c4fbf))
* **core:** Add tool counts and empty scope filter to tool scope components ([222db17](https://github.com/umbraco/Umbraco.AI/commit/222db17a80e7af9bc343244a2fd527bf4c1063b8))
* **core:** Add welcome dashboard for AI section ([9a5318b](https://github.com/umbraco/Umbraco.AI/commit/9a5318b9ea3bf0960e86f6906823c97f3cca3bd6))
* **core:** Improve welcome dashboard styling and content ([92c91e2](https://github.com/umbraco/Umbraco.AI/commit/92c91e224fe8839e0ac4637b2e420ebce307fa65))
* **core:** Integrate notification publishing into AIConnection and AIContext services ([3202194](https://github.com/umbraco/Umbraco.AI/commit/3202194b5a5ca941b2d9a70ab98eeb97aea0a447))
* **core:** Integrate notification publishing into AIProfileService ([595deb8](https://github.com/umbraco/Umbraco.AI/commit/595deb81ab2fc891b4bd94a85d959f77d2a7fd4b))
* **core:** Integrate rollback notifications into Core services ([fd157e8](https://github.com/umbraco/Umbraco.AI/commit/fd157e8981c46e132046fcee2de204a82e3bb13e))
* **frontend:** Add tool count tags to scope picker modals ([c9680ef](https://github.com/umbraco/Umbraco.AI/commit/c9680ef5314667c824116e484c0fc98c9f2fef60))
* **frontend:** Localize tool count display using function-based localization ([f8fd5ae](https://github.com/umbraco/Umbraco.AI/commit/f8fd5aeb5621c42f86b746f7da625e70e13e3bda))

### fix

* **core,agent,prompt,copilot:** Add client ready promises to prevent race conditions ([8b961db](https://github.com/umbraco/Umbraco.AI/commit/8b961dbf5c0c8e74198772c6ff44e570238e7c1d))
* **core,agent,prompt:** Migrate authorization to custom AI section ([c5b4503](https://github.com/umbraco/Umbraco.AI/commit/c5b4503031fa5612f636409cc876659e4632fe82))
* **core,agent:** Only filter context-bound tools (those with ForEntityTypes) ([8322ad0](https://github.com/umbraco/Umbraco.AI/commit/8322ad0f3e27a93b91ca295c3cc774f0694fc252))
* **core,prompt,agent:** Use IEventAggregator instead of INotificationPublisher for Umbraco v17 ([0385280](https://github.com/umbraco/Umbraco.AI/commit/03852809bb696a4eaeaf8150f3e30deb6f9377bb))
* **core:** Add IEventAggregator mocks to service unit tests ([30544ec](https://github.com/umbraco/Umbraco.AI/commit/30544ec7f8a215ec51f62ba3a3fb17f01c3fdc16))
* **core:** Add missing IEventAggregator to integration test setup ([312f67f](https://github.com/umbraco/Umbraco.AI/commit/312f67f6b0c6f7ad81500b14928d6dad375ca5d0))
* **core:** Fix AIFunctionFactoryTests to work with sealed AIToolScopeCollection ([6a0aa50](https://github.com/umbraco/Umbraco.AI/commit/6a0aa50fc5d5e63f2fdb187af097c33b850ab08b))
* **core:** Fix compilation errors in entity adapter tests ([8386a24](https://github.com/umbraco/Umbraco.AI/commit/8386a245aced4d8dc6c8a0fb89eddc940e7d9741))
* **core:** Fix entity contributor race condition ([83a99a4](https://github.com/umbraco/Umbraco.AI/commit/83a99a407e79582b43f92a9160ce64432457e62b))
* **core:** Fix race condition causing empty tool scope list ([8585c72](https://github.com/umbraco/Umbraco.AI/commit/8585c72fc30451b21a238bb8ec822a117f1aa803))
* **core:** Fix StatefulNotification constructor and update tests with IEventAggregator ([97eeceb](https://github.com/umbraco/Umbraco.AI/commit/97eeceb1125b05b1fa6d64a631d136735d75121b))
* **core:** Fix timezone detection in timestamp formatter ([0734deb](https://github.com/umbraco/Umbraco.AI/commit/0734deb46b96b7f4778a287ba40f72655f355c96))
* **core:** Fix timezone handling in AI Logs timestamps ([e6bfc33](https://github.com/umbraco/Umbraco.AI/commit/e6bfc33e30cc8f58114a86722c21f846e165ff93)), closes [#49](https://github.com/umbraco/Umbraco.AI/issues/49)
* **core:** Handle JsonElement deserialization in typed tools ([9f2772b](https://github.com/umbraco/Umbraco.AI/commit/9f2772b2fb1fa4e46dd24c4d8bb4b056b7ec5977)), closes [#48](https://github.com/umbraco/Umbraco.AI/issues/48)
* **core:** Skip encryption for configuration references in sensitive fields ([b425567](https://github.com/umbraco/Umbraco.AI/commit/b425567a04146e54ff50c945aa514be6123d0f36))
* **core:** Use correct extension API for frontend tool repository lookup ([2903ac8](https://github.com/umbraco/Umbraco.AI/commit/2903ac852a9538f4317abc7b15e8a16a5b6a998d))
* **core:** Use relative import to avoid circular dependency in tool controller ([dfb03fd](https://github.com/umbraco/Umbraco.AI/commit/dfb03fd240570abf56a271941655759eed593784))

### refactor

* **core,agent-ui,copilot:** Extract surface contributor into reusable kind ([7e2100c](https://github.com/umbraco/Umbraco.AI/commit/7e2100c5c3a69f81b71988378fc6997f4beaa5c5))
* **core,agent-ui,copilot:** Rename surface kind to agentSurface ([c578ef3](https://github.com/umbraco/Umbraco.AI/commit/c578ef3aa9a88f925241b2ea811dc83563d19a5c))
* **core,agent,copilot:** Rename SectionAlias to Section ([353e167](https://github.com/umbraco/Umbraco.AI/commit/353e1670fdcdc09f88c9055d81d7b688b693bccc))
* **core,frontend:** Construct group localization keys by convention ([c1806d0](https://github.com/umbraco/Umbraco.AI/commit/c1806d0816e56903d1a9e754ef5921a5c62e9251))
* **core,frontend:** Move group localization key construction to frontend ([dc9afd5](https://github.com/umbraco/Umbraco.AI/commit/dc9afd57f8534c495776d42dff40b0ac5b74067d))
* **core,prompt:** Rename PropertyChange to ValueChange ([bcc58fd](https://github.com/umbraco/Umbraco.AI/commit/bcc58fdc44178839d78ec4daf7f1a52828827720))
* **core:** Improve version history pagination layout ([22b7272](https://github.com/umbraco/Umbraco.AI/commit/22b7272e3b19760f783f1b9638c9eb63c3e90a9a))
* **core:** Remove documentType and mediaType from built-in scopes ([f0c4f16](https://github.com/umbraco/Umbraco.AI/commit/f0c4f166662835a8186c66b4ede7f339b3d62240))
* **core:** Remove pagination wrapper div and styles ([2360b12](https://github.com/umbraco/Umbraco.AI/commit/2360b1214e2879bbff2b301970324284caf6a20c))
* **core:** Replace custom pagination with uui-pagination component ([814bdb9](https://github.com/umbraco/Umbraco.AI/commit/814bdb90579e4813af71e050a4d660d26be14812))
* **core:** Replace Properties with Data field in AISerializedEntity ([d3edbbb](https://github.com/umbraco/Umbraco.AI/commit/d3edbbbf5a501b491628afb06b7f709a8ff6eb0c))
* **core:** Simplify field group localization key generation ([4f75f27](https://github.com/umbraco/Umbraco.AI/commit/4f75f27eda7871d18720f058705b2d2dc818041c))
* **core:** Update version diff column header from Alias to Name ([2a0eee0](https://github.com/umbraco/Umbraco.AI/commit/2a0eee0853c70cb1791b3d7a77fa275f060f3ffb))
* **core:** Use C# property initializers for field default values ([1687d95](https://github.com/umbraco/Umbraco.AI/commit/1687d9566416ec377cf45af5c3bc6c068b531621))
* **frontend:** Simplify model editor to always group fields ([4ae056e](https://github.com/umbraco/Umbraco.AI/commit/4ae056e6daf5d2b6907458838c8f77418a31c591))
* **frontend:** Update entity adapter types to use data field ([ae1fbdb](https://github.com/umbraco/Umbraco.AI/commit/ae1fbdbd0666ec207a85b5fb90596c8018bb4809))

## [1.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.0.0...Umbraco.AI@1.1.0) (2026-02-10)

### ⚠ BREAKING CHANGE

* **core:** Removes the DetailLevel setting from audit logs and changes
default persistence behavior.

- Remove AIAuditLogDetailLevel enum (was never checked in code)
- Remove DetailLevel from AIAuditLog model and AIAuditLogEntity
- Remove DetailLevel from API response models
- Change PersistPrompts default from false to true
- Change PersistResponses default from false to true
- Keep PersistFailureDetails default as true
- Create database migrations to drop DetailLevel column (SQL Server & SQLite)
- Update docs to reference PersistPrompts/PersistResponses

The three boolean flags provide clearer, more flexible control than abstract
detail levels. Users can still disable any persistence option in
appsettings.json if needed for privacy.


### feat

* add missing properties to uaiProfile ([701c738](https://github.com/umbraco/Umbraco.AI/commit/701c7383cc26e1fdc7c2d81c7bb17d0797435b54))
* **core,agent,copilot:** Add tool metadata flow for scope and destructive permissions ([6e9efbc](https://github.com/umbraco/Umbraco.AI/commit/6e9efbc5cd01b4fb79ec3731a47e4ca64b05efb7))
* **core,agent,prompt:** Add alias existence API endpoints ([f48d7e9](https://github.com/umbraco/Umbraco.AI/commit/f48d7e9eb8218fee27adbb8bec00ed74c0c897ff))
* **core,agent,prompt:** Add visual error indicators for duplicate alias validation ([cdc56f0](https://github.com/umbraco/Umbraco.AI/commit/cdc56f0ea9f394a6acbbe7e8f43cd12bfbee4a65))
* **core:** Add ConnectionAliasExistsAsync and ProfileAliasExistsAsync methods ([b1d1f95](https://github.com/umbraco/Umbraco.AI/commit/b1d1f95fc835ead5cb69d2f6181c143183eabf7e))
* **core:** Add context alias uniqueness validation backend ([76e85ff](https://github.com/umbraco/Umbraco.AI/commit/76e85ffe8bc9df86a37d5aac67f89955a396c2e3))
* **core:** Add generic user-group-settings-list component ([6978289](https://github.com/umbraco/Umbraco.AI/commit/697828987fbdcabdd355ab19f699a4293d905db1))
* **core:** Add localization entries for built-in tools ([9c69a2a](https://github.com/umbraco/Umbraco.AI/commit/9c69a2a1a73592048bcbcc9ea2fcb4ba7717d0fd))
* **core:** Add localization for get_umbraco_media tool ([41d9647](https://github.com/umbraco/Umbraco.AI/commit/41d96478c4b1f13e4f76c8fa394d95e8f085791e))
* **core:** Add localization support for tool names in picker ([bfb1390](https://github.com/umbraco/Umbraco.AI/commit/bfb1390f6ef03b2f32a6787f183c4d96d9d355d5))
* **core:** Add tool scope API endpoint ([2c2f913](https://github.com/umbraco/Umbraco.AI/commit/2c2f9135a710c0f2ca1c0e6a7affe5c280f4da17))
* **core:** Add validation to Profile workspace ([3f9f3f4](https://github.com/umbraco/Umbraco.AI/commit/3f9f3f4719ddc9604d40da04ac9764c94d86a5fd))
* **core:** Display full scope/tool info in permission override components ([e014db6](https://github.com/umbraco/Umbraco.AI/commit/e014db66b9ae199c8e7a54f5a6f0661fb75436de))
* **core:** Make user group list items clickable to open editor ([0b06162](https://github.com/umbraco/Umbraco.AI/commit/0b06162cdb5a0a1d5f7491e8b03d00e28baa7ee6))
* **core:** Replace text input with tool picker modal in tool permissions override ([02d50ed](https://github.com/umbraco/Umbraco.AI/commit/02d50eda4812d46f94fef11a4b59e04bedb2090a))
* **core:** Update built-in tool scope icons ([8639ba7](https://github.com/umbraco/Umbraco.AI/commit/8639ba72850d7724bb5ebbc323ef9f8f10b8e89a))
* **frontend:** Add validation localization strings ([a5094f9](https://github.com/umbraco/Umbraco.AI/commit/a5094f9bf70064025f6967bf3d2592f74a229925))
* **frontend:** Implement Connection workspace validation ([a4c655d](https://github.com/umbraco/Umbraco.AI/commit/a4c655d3a3e3c3ecb54183b63ba0733fe96950aa))

### fix

* **core,agent,prompt:** Add checkValidity() to trigger visual validation state ([b1dc012](https://github.com/umbraco/Umbraco.AI/commit/b1dc0129791129e28becc7b8ff9165d72e628000))
* **core,agent,prompt:** Escape hyphen in regex pattern ([49092af](https://github.com/umbraco/Umbraco.AI/commit/49092afef2ce95239bbc33cd748df9d5fdb37fbd))
* **core,agent,prompt:** Fix validation blocking by calling checkValidity() method ([1766901](https://github.com/umbraco/Umbraco.AI/commit/1766901e5e308235aed721bdbfc90d84e3c07fd5))
* **core,agent,prompt:** Fix validation issues from code review ([5984276](https://github.com/umbraco/Umbraco.AI/commit/5984276e463b7dccd625edf1181c4c950b6555a7))
* **core,agent,prompt:** Properly block save on duplicate alias via validation messages ([908d1c8](https://github.com/umbraco/Umbraco.AI/commit/908d1c8592755e08a88e92ef0e246b0783479da5))
* **core,agent,prompt:** Use setCustomValidity for visual error display ([346f0e8](https://github.com/umbraco/Umbraco.AI/commit/346f0e8ad04776c0b39c67d39695ce00962c7520))
* **core,agent:** Fix breaking unit tests ([14f9c47](https://github.com/umbraco/Umbraco.AI/commit/14f9c4705fa50065501df3c4b88357db185d2858))
* **core,tools:** Fix TypeScript compilation errors ([feae61a](https://github.com/umbraco/Umbraco.AI/commit/feae61a279c8181e189c4206a29375309078cb7c))
* **core:** Actually write the entity key to the system prompt as context ([fb5cefd](https://github.com/umbraco/Umbraco.AI/commit/fb5cefd48c38ef9c0310d3cd62aaf0b7ac10d721))
* **core:** Add AISettingsEntity to migration designer files ([bc5cd43](https://github.com/umbraco/Umbraco.AI/commit/bc5cd4364ec701739e2266b5f521f75ef77178b0))
* **core:** Add missing localization keys for workspace labels ([77c3722](https://github.com/umbraco/Umbraco.AI/commit/77c37228fc36a87fa364b60b17e8cd9e32773337)), closes [#2](https://github.com/umbraco/Umbraco.AI/issues/2)
* **core:** Add null check for userGroupId from picker ([138ac4e](https://github.com/umbraco/Umbraco.AI/commit/138ac4ee0445943c3a720b0cda2dfe1bd89d4550))
* **core:** Fixed core package being too liberal with the umbraco-marketplace tag ([5c660a0](https://github.com/umbraco/Umbraco.AI/commit/5c660a07e6352df18265eac43f52bf47ea660cb9))
* **core:** Include AISettings table in GUID user ID migration ([96c76fa](https://github.com/umbraco/Umbraco.AI/commit/96c76fa2e867ca4f7b519f50afaba06daabe7942)), closes [#44](https://github.com/umbraco/Umbraco.AI/issues/44)
* **core:** Instantiate UmbUserGroupItemRepository directly ([90486e5](https://github.com/umbraco/Umbraco.AI/commit/90486e511dfd66c81d001382a884b6d113af36c7))
* **core:** Make ToolScopeMapDefinition public for auto-discovery ([a14e2ce](https://github.com/umbraco/Umbraco.AI/commit/a14e2cefbeed23bab1e9ad76334f30c3a51e0314))
* **core:** Register ToolScopeMapDefinition with DI container ([7d4b114](https://github.com/umbraco/Umbraco.AI/commit/7d4b11405c0088599b7e79a00092aadd4d3f6d85))
* **core:** Reload tool picker items when frontendTools property changes ([7babd11](https://github.com/umbraco/Umbraco.AI/commit/7babd114e5790991599278f7e83f1e543854fffc))
* **core:** Use relative imports in tool-scope-permissions component ([47bf187](https://github.com/umbraco/Umbraco.AI/commit/47bf187618469296ba79a2bffc8be5cd37f9ba65))
* **core:** Use user group repository instead of direct API access ([e8a2998](https://github.com/umbraco/Umbraco.AI/commit/e8a2998080e39fff85c8ff877800a8f693d4a95c))
* **frontend:** Fix TypeScript compilation errors for workspace validation ([277abc6](https://github.com/umbraco/Umbraco.AI/commit/277abc61b519655bd3c989d35e5850011d5e265f))
* **frontend:** Validate auto-generated aliases on name change ([35dbe84](https://github.com/umbraco/Umbraco.AI/commit/35dbe848759643e2176e241ff6bf05e8455d8573))

### refactor

* **core:** Extract toCamelCase to shared utility ([4ebdc74](https://github.com/umbraco/Umbraco.AI/commit/4ebdc740bf831ff8031db0b7d81c9c834e786836))
* **core:** Move tool scope permissions component to Core ([e084fab](https://github.com/umbraco/Umbraco.AI/commit/e084fab20d1d64a39fab1eb9041cff7f8d093bd6))
* **core:** Remove unused DetailLevel setting and set PersistX defaults to true ([d9c8a75](https://github.com/umbraco/Umbraco.AI/commit/d9c8a757756a52d4e07a330ef143af239999e74a))
* **core:** Update tool scope permissions export path ([644967f](https://github.com/umbraco/Umbraco.AI/commit/644967f8ed88b6d5b19748bfddba0b66bd1947bc))

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.0.0...Umbraco.AI@1.0.1) (2026-02-04)

### ⚠ BREAKING CHANGE

* **core:** Removes the DetailLevel setting from audit logs and changes
default persistence behavior.

- Remove AIAuditLogDetailLevel enum (was never checked in code)
- Remove DetailLevel from AIAuditLog model and AIAuditLogEntity
- Remove DetailLevel from API response models
- Change PersistPrompts default from false to true
- Change PersistResponses default from false to true
- Keep PersistFailureDetails default as true
- Create database migrations to drop DetailLevel column (SQL Server & SQLite)
- Update docs to reference PersistPrompts/PersistResponses

The three boolean flags provide clearer, more flexible control than abstract
detail levels. Users can still disable any persistence option in
appsettings.json if needed for privacy.

### feat

* add missing properties to uaiProfile ([701c738](https://github.com/umbraco/Umbraco.AI/commit/701c7383cc26e1fdc7c2d81c7bb17d0797435b54))

### fix

* **core:** Fixed core package being too liberal with the umbraco-marketplace tag ([5c660a0](https://github.com/umbraco/Umbraco.AI/commit/5c660a07e6352df18265eac43f52bf47ea660cb9))

### refactor

* **core:** Remove unused DetailLevel setting and set PersistX defaults to true ([d9c8a75](https://github.com/umbraco/Umbraco.AI/commit/d9c8a757756a52d4e07a330ef143af239999e74a))

## [1.0.0] - 2026-02-03

Initial release.

[1.0.0]: https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI@1.0.0
