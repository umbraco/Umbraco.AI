# Changelog - Umbraco.AI.Prompt

All notable changes to Umbraco.AI.Prompt will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@19.0.1...Umbraco.AI.Prompt@19.1.0) (2026-12-21)

### feat

* **prompt:** Let a prompt use the signed-in user's personal context (#851) ([ec38976](https://github.com/umbraco/Umbraco.AI/commit/ec38976e1d6c55bda5973a61a63d1ac3610a88ef)), closes [#851](https://github.com/umbraco/Umbraco.AI/issues/851)

### fix

* **core,search,agent,prompt,conversations:** Start SQLite write scopes with a write (#927) ([da65ea5](https://github.com/umbraco/Umbraco.AI/commit/da65ea594b186abe6f5a06e1a0b192d2ddbb4488)), closes [#927](https://github.com/umbraco/Umbraco.AI/issues/927) [#892](https://github.com/umbraco/Umbraco.AI/issues/892) [#901](https://github.com/umbraco/Umbraco.AI/issues/901)
* **prompt:** Rename the TipTap Tool display mode to Rich Text Editor (TipTap) (#926) ([8228e8e](https://github.com/umbraco/Umbraco.AI/commit/8228e8efcd514cbbb240050f2782238a8b10f790)), closes [#926](https://github.com/umbraco/Umbraco.AI/issues/926) [#910](https://github.com/umbraco/Umbraco.AI/issues/910) [#922](https://github.com/umbraco/Umbraco.AI/issues/922)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@19.0.0...Umbraco.AI.Prompt@19.0.1) (2026-12-14)

### fix

* **prompt:** Show an exact match first in the Availability property and document type pickers, closes [#873](https://github.com/umbraco/Umbraco.AI/issues/873)

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@19.0.0-rc.1...Umbraco.AI.Prompt@19.0.0) (2026-12-10)

### ⚠ BREAKING CHANGES

* Knowledge sets are opt-in per agent and prompt: installing a package no longer makes its knowledge sets available to every request. A set reaches an agent or prompt only when assigned to it (or passed as an override). On upgrade, existing standard agents and prompts are given every installed set once.

### feat

* **core,agent,prompt,automate,agent-deploy,prompt-deploy,copilot-workspace:** Granular permissions (#805) ([d7fe168](https://github.com/umbraco/Umbraco.AI/commit/d7fe168530eb367876942d6805113655bdbe0cb1)), closes [#805](https://github.com/umbraco/Umbraco.AI/issues/805) [#779](https://github.com/umbraco/Umbraco.AI/issues/779)
* Make knowledge sets opt-in per agent and prompt (v19) (#848) ([192e4e6](https://github.com/umbraco/Umbraco.AI/commit/192e4e6d11afc6188ded79cb76a6e43869c2636c)), closes [#848](https://github.com/umbraco/Umbraco.AI/issues/848) [#849](https://github.com/umbraco/Umbraco.AI/issues/849)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@18.4.1...Umbraco.AI.Prompt@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.

### feat

* **core,agent,prompt,copilot-workspace:** Place entity actions in CMS 19 action groups ([b15e020](https://github.com/umbraco/Umbraco.AI/commit/b15e0203b57af7fe308cfe0009f44ba2a12988eb))
* **core,agent,prompt:** Group AI property actions under an AI action group ([03d6306](https://github.com/umbraco/Umbraco.AI/commit/03d6306230651949ae067ede736f670180a04bea))

### fix

* **core,prompt,agent,conversations,search:** Run database migrations before other packages start ([72f391b](https://github.com/umbraco/Umbraco.AI/commit/72f391ba1e3a6f133b16d673bc487661e6818275))
* **prompt:** Keep pre-19 scope rules matching migrated property editors ([6f983ee](https://github.com/umbraco/Umbraco.AI/commit/6f983ee98ed5c2e4fba97858d0d5a20ac76c9816))

## [18.4.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@18.4.0...Umbraco.AI.Prompt@18.4.1) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@18.3.0...Umbraco.AI.Prompt@18.4.0) (2026-10-19)

### feat

* **core,prompt,agent:** Let packages create items with a known Id ([a781dd4](https://github.com/umbraco/Umbraco.AI/commit/a781dd4d1be3241e1d491eef28e1d3db31008970)), closes [#545](https://github.com/umbraco/Umbraco.AI/issues/545) [#544](https://github.com/umbraco/Umbraco.AI/issues/544)
* **core,prompt:** Add call duration and failed call count to test run usage ([d2df2e6](https://github.com/umbraco/Umbraco.AI/commit/d2df2e676ce4250de864136ed08db30b7887edd5))

### fix

* **core,agent,prompt:** Count agent and prompt runs, not every AI call in them ([60ec260](https://github.com/umbraco/Umbraco.AI/commit/60ec260e18453f2eba8af840ad9b5a450f903136)), closes [#564](https://github.com/umbraco/Umbraco.AI/issues/564)
* **prompt,core:** Use shared general terms in the prompt preview dialog ([aa8a405](https://github.com/umbraco/Umbraco.AI/commit/aa8a405fc0a13ac5ce997a0db8d45da87c99836d))
* **prompt:** Fill the documented name and contentTypeAlias template variables ([d593a16](https://github.com/umbraco/Umbraco.AI/commit/d593a16aff6b01e31738d7a3c03435095e413ecb)), closes [#514](https://github.com/umbraco/Umbraco.AI/issues/514)
* **prompt:** Make the prompt preview dialog text translatable ([0e8c2c0](https://github.com/umbraco/Umbraco.AI/commit/0e8c2c0feefe536df30cabd599fb90ea42645bae))
* **prompt:** Require a selection for TipTap prompts that use it ([32fc40e](https://github.com/umbraco/Umbraco.AI/commit/32fc40e468740bc4f0c611eb9bf90f3c27195136)), closes [#498](https://github.com/umbraco/Umbraco.AI/issues/498)
* **prompt:** Return the right status for provider errors and log expected rejections as warnings ([86bbb27](https://github.com/umbraco/Umbraco.AI/commit/86bbb2700c235f38cc5eecb71aef264926b8c09f))
* **prompt:** Show the empty-result message for structured prompt results ([aa6c8c1](https://github.com/umbraco/Umbraco.AI/commit/aa6c8c137c4379188a127d1b53a8f9a58d3b2928)), closes [#499](https://github.com/umbraco/Umbraco.AI/issues/499)
* **prompt:** Show why a prompt failed instead of a generic error, and log it ([ab0e772](https://github.com/umbraco/Umbraco.AI/commit/ab0e772fb70357177c119494b0529ea27d9c876f)), closes [#233](https://github.com/umbraco/Umbraco.AI/issues/233)
* **prompt:** Tell the user when a prompt returns an empty result and keep Regenerate ([74feab3](https://github.com/umbraco/Umbraco.AI/commit/74feab324d6be994e44b10eec7d26fa469827a19)), closes [#499](https://github.com/umbraco/Umbraco.AI/issues/499)

## [18.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@18.2.3...Umbraco.AI.Prompt@18.3.0) (2026-10-05)

### feat

* **agent-ui,prompt:** Show an AI-generated notice on chat and prompt responses ([ad5bab8](https://github.com/umbraco/Umbraco.AI/commit/ad5bab80cbcebd50978c6da4184076a12025e365))
* **settings,agent-ui,prompt,deploy:** Add a setting to control the AI disclosure notice ([c292e59](https://github.com/umbraco/Umbraco.AI/commit/c292e59f84a17a88d5f2b6caf4c12b1e4e1e3817))
* **settings,agent-ui,prompt:** Make the AI disclosure notice dismissible per location ([6976bac](https://github.com/umbraco/Umbraco.AI/commit/6976bac026e9268fb0e715e6b1ea5cc0604c3c58))

### fix

* **prompt:** Keep the user's prompt when retrying a multi-option response ([b2f541a](https://github.com/umbraco/Umbraco.AI/commit/b2f541a74563b05fe01d04e33716b61f35c7e37e))

## [18.2.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@18.2.2...Umbraco.AI.Prompt@18.2.3) (2026-08-17)

### fix

* **core,agent,prompt,copilot:** Stop leaking internal components into the shared entry file (#325) ([0d176e7](https://github.com/umbraco/Umbraco.AI/commit/0d176e779e6e440a9831466b841dc10954d9e8b7)), closes [#325](https://github.com/umbraco/Umbraco.AI/issues/325) [#324](https://github.com/umbraco/Umbraco.AI/issues/324)

## [18.2.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@18.2.0...Umbraco.AI.Prompt@18.2.2) (2026-08-11)

### Internal

* Bump to align with Umbraco.AI 18.3.0.

## [18.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@18.1.0...Umbraco.AI.Prompt@18.2.0) (2026-07-27)

### feat

* **core,prompt:** Simplified property value transformers for AI Prompt generation ([ed20823](https://github.com/umbraco/Umbraco.AI/commit/ed20823c0071f8acef63bf1ef495a7f6c773fc5a)), closes [#249](https://github.com/umbraco/Umbraco.AI/issues/249)

### fix

* **prompt:** Fail fast when property schema can't be constrained for structured output ([01fe625](https://github.com/umbraco/Umbraco.AI/commit/01fe625e46ffd8e18be4f0eaf20c9cfca9cc63a1)), closes [#249](https://github.com/umbraco/Umbraco.AI/issues/249)
* **prompt:** Serialize correct culture in split-view property actions (#263) ([2a538cf](https://github.com/umbraco/Umbraco.AI/commit/2a538cf7714352b3ed6013265b22a777b8f5060d)), closes [#263](https://github.com/umbraco/Umbraco.AI/issues/263) [#202](https://github.com/umbraco/Umbraco.AI/issues/202)

## [18.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@18.0.1...Umbraco.AI.Prompt@18.1.0) (2026-07-13)

### feat

* **prompt:** Enable AI wand on all property editors via value schemas ([628dc1c](https://github.com/umbraco/Umbraco.AI/commit/628dc1c696257f566d155bb695c754cac3a080d2)), closes [#239](https://github.com/umbraco/Umbraco.AI/issues/239)

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@18.0.0...Umbraco.AI.Prompt@18.0.1) (2026-07-06)

### fix

* **api,deps:** Regenerate OpenAPI clients and reconcile hey-api version ([1bd31c9](https://github.com/umbraco/Umbraco.AI/commit/1bd31c96f3799c5b844d1f662b58018e9f2bd0e1)), closes [#216](https://github.com/umbraco/Umbraco.AI/issues/216) [#217](https://github.com/umbraco/Umbraco.AI/issues/217)

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@17.0.0...Umbraco.AI.Prompt@18.0.0) (2026-06-25)

### Internal

* Bump major version to align with Umbraco CMS v18.

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.8.8...Umbraco.AI.Prompt@17.0.0) (2026-06-22)

### feat

* **core,agent,prompt,search:** Use dedicated connection for custom AI connection strings ([ca01d98](https://github.com/umbraco/Umbraco.AI/commit/ca01d98c4c76b471c736a47659cfcab99a3733bd)), closes [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)
* **core,prompt,agent:** Add usage-by-feature telemetry and generic extension sweep ([df287c7](https://github.com/umbraco/Umbraco.AI/commit/df287c7d9767ccc6273a78a256ac3244a1ac9b7c))
* **prompt:** Add usage telemetry provider for CMS telemetry report ([b6d9290](https://github.com/umbraco/Umbraco.AI/commit/b6d9290b6e891df2c72a06d9258ab4d08f6c93c0))

## [1.8.8](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.8.7...Umbraco.AI.Prompt@1.8.8) (2026-06-04)

### Internal

* Rebuilt against the Umbraco.AI 1.14.0 editable-model service refactor.

## [1.8.7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.8.6...Umbraco.AI.Prompt@1.8.7) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.8.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.8.4...Umbraco.AI.Prompt@1.8.6) (2026-05-20)

### Internal

* Bump to align with Umbraco.AI 1.12.0.

## [1.8.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.8.2...Umbraco.AI.Prompt@1.8.4) (2026-05-14)

### Internal

* Bump `@umbraco-cms/backoffice` peer dependency to `^17.4.0`.
* Bump to align with Umbraco.AI 1.11.0.

## [1.8.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.8.1...Umbraco.AI.Prompt@1.8.2) (2026-05-06)

### fix

* **prompt:** Extract display value from prompt result options for grading ([bc7046f](https://github.com/umbraco/Umbraco.AI/commit/bc7046ffb08fe7483e87ec54043768cd8b17a849)), closes [#142](https://github.com/umbraco/Umbraco.AI/issues/142)

## [1.8.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.8.0...Umbraco.AI.Prompt@1.8.1) (2026-04-30)

### fix

* **core,agent,prompt:** Bind default response interceptors with silent 401 refresh on generated clients ([dd529ab](https://github.com/umbraco/Umbraco.AI/commit/dd529abae106c813ce8fe41c9b93792571e80517))

## [1.8.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.7.0...Umbraco.AI.Prompt@1.8.0) (2026-04-16)

### feat

* **core,prompt:** Add element context for blocks in prompt execution ([d7684bf](https://github.com/umbraco/Umbraco.AI/commit/d7684bf92a8ab3f5049d4aa9ffea8ace76580080))
* **core,prompt:** Image crop syntax + auto-downscale for AI prompts (#123) ([4e6f8c3](https://github.com/umbraco/Umbraco.AI/commit/4e6f8c3f1138074904dbf17cbe4569118589280f)), closes [#123](https://github.com/umbraco/Umbraco.AI/issues/123) [umbraco/Umbraco.AI#122](https://github.com/umbraco/Umbraco.AI/issues/122)

### fix

* **core,prompt,agent,search:** Fix EF Core migrations failing on startup ([51069e9](https://github.com/umbraco/Umbraco.AI/commit/51069e955c96c4dba4b6cd43aa3634e7d5d5f930)), closes [#121](https://github.com/umbraco/Umbraco.AI/issues/121)
* **prompt:** Align tiptap dropdown style for description-less items ([b80ef58](https://github.com/umbraco/Umbraco.AI/commit/b80ef5864b7a6844bf805e184691f140a4faf3bc))

## [1.7.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.6.0...Umbraco.AI.Prompt@1.7.0) (2026-04-08)

* Add custom connection string and per-product migrations history table (#117) ([237e545](https://github.com/umbraco/Umbraco.AI/commit/237e54568f6297a62d9649732735cfd248d25ca9)), closes [#117](https://github.com/umbraco/Umbraco.AI/issues/117) [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)
* Add structured output support for chat and agents (#118) ([48f68d2](https://github.com/umbraco/Umbraco.AI/commit/48f68d29ff15bf6c80ce261fcd7037ddf9d513b4)), closes [#118](https://github.com/umbraco/Umbraco.AI/issues/118)

### feat

* **core,prompt,anthropic:** Add structured output via M.E.AI and fix prompt display ([d267d2d](https://github.com/umbraco/Umbraco.AI/commit/d267d2d8cbcd6c7e9d42efb6e8ae32092e5582f1))
* **prompt:** Use structured output to prevent LLM preamble in prompt responses ([e972aa9](https://github.com/umbraco/Umbraco.AI/commit/e972aa9399eb053540e13cb347ce66aba7433551))

## [1.6.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.5.0...Umbraco.AI.Prompt@1.6.0) (2026-03-26)

### feat

* **prompt:** Migrate prompt execution to inline chat builder API ([0a134ce](https://github.com/umbraco/Umbraco.AI/commit/0a134ce44e285b7a0aaf71b1b4307372069c5ea7))

## [1.5.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.4.0...Umbraco.AI.Prompt@1.5.0) (2026-03-16)

### feat

* **core,prompt,agent:** Add Governance tab to profile, prompt, and agent workspaces ([9983fdd](https://github.com/umbraco/Umbraco.AI/commit/9983fddf3f06b796230f263774ad25660d71307a))
* **core,prompt,agent:** Add guardrail integrations for Prompt, Agent, and Tests ([b3a9b04](https://github.com/umbraco/Umbraco.AI/commit/b3a9b045d5d2e33d2da3de5bc2bf4843911d15c1))
* **core,prompt,agent:** Show guardrail name in evaluation results and support delete by alias ([ff4cf0b](https://github.com/umbraco/Umbraco.AI/commit/ff4cf0bcab19e2ebd949080023b3e741dbd9c0c3))

### fix

* **core,agent,prompt:** Fix SQLite migration NullReferenceException in Development mode ([44306b9](https://github.com/umbraco/Umbraco.AI/commit/44306b9abc7bbe1846c7b3e5a88d2487f2b9c549))
* **core,prompt,agent,copilot:** Add white-space nowrap to all uui-tag elements ([e4e9c04](https://github.com/umbraco/Umbraco.AI/commit/e4e9c04e3cbe7eb1c8782c20915032081d421f55))
* **core,prompt,agent:** Fix UI labels, noResults localization key, and regenerate API clients ([dde99b2](https://github.com/umbraco/Umbraco.AI/commit/dde99b2770c675afc8b7979a3b737f06558bdaee))
* **prompt:** Persist GuardrailIds in Prompt database table ([8accf48](https://github.com/umbraco/Umbraco.AI/commit/8accf48dbba81e97bbc6ce4225d2b9a6ec6cb9a6))

### refactor

* **core,agent,prompt:** Move ConfigureDatabaseProvider to DbContext classes ([6f086dd](https://github.com/umbraco/Umbraco.AI/commit/6f086dd17b4aedb9be0f7594e0fe40aa50ca03d8))
* **core,agent,prompt:** Remove redundant DataDirectory resolution from migration handlers ([b089bf1](https://github.com/umbraco/Umbraco.AI/commit/b089bf1b7e8da0eeaf9b2904c9cf2ca656342324))
* **core,agent,prompt:** Simplify migration handler fix and correct root cause diagnosis ([c2dc3ec](https://github.com/umbraco/Umbraco.AI/commit/c2dc3ec43f99911a61e9e3737427e5ad6ffc62b7))
* **prompt:** Move description to be first ([c2d9e54](https://github.com/umbraco/Umbraco.AI/commit/c2d9e540f545f7d2090a095d6b0625e27987ce2b))

## [1.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.3.1...Umbraco.AI.Prompt@1.4.0) (2026-03-12)

### feat

* **prompt:** Add Block List/Grid editor support for prompts (#87) ([58c2e71](https://github.com/umbraco/Umbraco.AI/commit/58c2e71e258dd1eeb8ca16932956db357ad27736)), closes [#87](https://github.com/umbraco/Umbraco.AI/issues/87) [#38](https://github.com/umbraco/Umbraco.AI/issues/38)
* **frontend,prompt:** Add entity picker and entity property picker editors ([1a78156](https://github.com/umbraco/Umbraco.AI/commit/1a78156823a4292243994aaf8904d234876c80ff))
* **prompt,agent:** Add execution options for test framework ([340fa18](https://github.com/umbraco/Umbraco.AI/commit/340fa1848a4709daaef7cba6fba52a7f4ea05bcf))
* **prompt:** Add Prompt test feature for AI Testing ([bd98839](https://github.com/umbraco/Umbraco.AI/commit/bd988396d04c92902268c761e2665aa42abdc076))
* **prompt:** Add test feature entity repository ([a122a8d](https://github.com/umbraco/Umbraco.AI/commit/a122a8debafd5639008bacfe86e497158b41629b))
* TipTap AI prompt integration with selection support (#86) ([e0c3f24](https://github.com/umbraco/Umbraco.AI/commit/e0c3f24f9f9d95497a3d71c61ecc7f8b59e08453)), closes [#86](https://github.com/umbraco/Umbraco.AI/issues/86)

### fix

* **core,prompt,agent:** Fix test feature config deserialization and transcript accuracy ([a0205c4](https://github.com/umbraco/Umbraco.AI/commit/a0205c4e9e0631e3857f6168e4318514fc947228))
* **core,prompt,agent:** Fix test feature repository matching ([6481cbf](https://github.com/umbraco/Umbraco.AI/commit/6481cbf6ca689465aaf58b924403932ede9d3258))
* **prompt,agent:** Fix build errors from Core API changes ([344b5c3](https://github.com/umbraco/Umbraco.AI/commit/344b5c341cbc3247c8c7b28ddcba23f970edcb7b))

### refactor

* **agent,prompt:** Simplify test target resolution to use TestTargetId directly ([b008c16](https://github.com/umbraco/Umbraco.AI/commit/b008c16ca48e3c3a2294c17b3accba6ef08fb9db))
* **core,agent,prompt:** Standardize pagination to use tuples ([a9eb52c](https://github.com/umbraco/Umbraco.AI/commit/a9eb52ca613a4ef0ecc6dd3cbede50f3ac53706d))
* **core,agent,prompt:** Use JsonElement for test case data ([dd5c2f0](https://github.com/umbraco/Umbraco.AI/commit/dd5c2f02be1c024bc1ad804c348edf080c47dcac))
* **core,prompt,agent:** Remove AITestCase wrapper class ([b0bbd33](https://github.com/umbraco/Umbraco.AI/commit/b0bbd33350d1aa24aac17d25c507beed292ec915))
* **core,prompt,agent:** Use strong types and consistent JSON serializer options ([e26d786](https://github.com/umbraco/Umbraco.AI/commit/e26d786a023862bdfca899bf7bc31374c2b1f63c))
* **prompt:** Change order of prompt feature config fields ([f8f8037](https://github.com/umbraco/Umbraco.AI/commit/f8f803771b5bdf58de9f1c6c6e72de5c455f015d))

## [1.3.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.3.0...Umbraco.AI.Prompt@1.3.1) (2026-03-04)

## [1.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.2.0...Umbraco.AI.Prompt@1.3.0) (2026-03-02)

### feat

* **prompt:** Add profile deletion protection for prompts ([dccfeca](https://github.com/umbraco/Umbraco.AI/commit/dccfecaa783a57d184ed6ad13b6858b867cb8ab4))
* **prompt:** Add Umbraco.AI.Deploy.Prompt package ([d1916c9](https://github.com/umbraco/Umbraco.AI/commit/d1916c939d92a2406868f5045293fe14d4191121))

### fix

* **core,prompt,agent:** Fix compilation errors in Deploy packages ([3efbbb2](https://github.com/umbraco/Umbraco.AI/commit/3efbbb2cd780624419f9e069e5996f10494bd843))

## [1.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.1.0...Umbraco.AI.Prompt@1.2.0) (2026-02-17)

### feat

* **core,prompt,agent:** Add persistent menu highlighting for entity containers ([dd9cf3a](https://github.com/umbraco/Umbraco.AI/commit/dd9cf3a6aac91278a8003befc5c7719e4c0e7fd9))
* **prompt:** Add AIPrompt lifecycle notifications and service integration ([89690d7](https://github.com/umbraco/Umbraco.AI/commit/89690d7030e5a91530c9b4d439d3e036094dfafe))
* **prompt:** Add OptionCount property to domain model and database ([920fc29](https://github.com/umbraco/Umbraco.AI/commit/920fc296c3868eb541b5ee6669993f391e152c2a))
* **prompt:** Add OptionCount to API models, mappings, and validation ([f7ad317](https://github.com/umbraco/Umbraco.AI/commit/f7ad317e01dac5322c0df1047932c37571d13968))
* **prompt:** Add optionCount to frontend detail model and mappers ([af952e5](https://github.com/umbraco/Umbraco.AI/commit/af952e556fdb78de57e37d6b993a94df419cc186))
* **prompt:** Add prompt execution notifications ([9a26c2f](https://github.com/umbraco/Umbraco.AI/commit/9a26c2f7a84293fb596719ea77e925ad8641ef6f))
* **prompt:** Add Result Type dropdown with conditional option count input ([6bf8215](https://github.com/umbraco/Umbraco.AI/commit/6bf821541ed5c71357cbb9b085c07a527c2562de))
* **prompt:** Add ResultOptions with unified structure for execution results ([0830c91](https://github.com/umbraco/Umbraco.AI/commit/0830c916f16846802ba9c946f5c4d1cc6232cfc8))
* **prompt:** Add sync icon to retry button in preview modal ([67c584c](https://github.com/umbraco/Umbraco.AI/commit/67c584cc5ba3d34e142f2e657bf2fd4fc876ca16))
* **prompt:** Add TypeScript types for ResultOptions ([131a05d](https://github.com/umbraco/Umbraco.AI/commit/131a05d91f35d16929a4201587bd30a68335e81b))
* **prompt:** Create dedicated Availability workspace view ([3017ca7](https://github.com/umbraco/Umbraco.AI/commit/3017ca77afd4a2b5835b33a7a0ef6c7287930073))
* **prompt:** Implement frontend for OptionCount and ResultOptions ([4d287b3](https://github.com/umbraco/Umbraco.AI/commit/4d287b37f1be574aa60a3dac0249f6ed134fe7e4))
* **prompt:** Implement OptionCount execution logic with retry ([1d24a8d](https://github.com/umbraco/Umbraco.AI/commit/1d24a8d54c11f45485657a2a0681bf9953b7c4a3))

### fix

* **core,agent,prompt,copilot:** Add client ready promises to prevent race conditions ([8b961db](https://github.com/umbraco/Umbraco.AI/commit/8b961dbf5c0c8e74198772c6ff44e570238e7c1d))
* **core,agent,prompt:** Migrate authorization to custom AI section ([c5b4503](https://github.com/umbraco/Umbraco.AI/commit/c5b4503031fa5612f636409cc876659e4632fe82))
* **core,prompt,agent:** Use IEventAggregator instead of INotificationPublisher for Umbraco v17 ([0385280](https://github.com/umbraco/Umbraco.AI/commit/03852809bb696a4eaeaf8150f3e30deb6f9377bb))
* **prompt:** Add OptionCount to entity factory mappings ([1fe6658](https://github.com/umbraco/Umbraco.AI/commit/1fe665887d0fa3e561c3efcc52698a7838b63ea1))
* **prompt:** Fix string interpolation syntax in format instructions ([5fb8e87](https://github.com/umbraco/Umbraco.AI/commit/5fb8e87a888a21c7f951459a8e846a54b39cd5ad))
* **prompt:** Include error details in prompt execution failures ([0c8ba29](https://github.com/umbraco/Umbraco.AI/commit/0c8ba293f7142fea447ce440978dce9e73bf0b6e))
* **prompt:** Standardize prompt scope dimension labels ([810125e](https://github.com/umbraco/Umbraco.AI/commit/810125e255217915c6ed340133c9db956777d6f8))
* **prompt:** Update frontend types to use resultOptions instead of valueChanges ([af661dc](https://github.com/umbraco/Umbraco.AI/commit/af661dce6559f7321f79c6860807c0c3fd265e19))
* **prompt:** Use correct uui-select pattern with .options property ([1ede13e](https://github.com/umbraco/Umbraco.AI/commit/1ede13edbb0b122b3712b1cfaee3b01dbaec9527))

### refactor

* **core,prompt:** Rename PropertyChange to ValueChange ([bcc58fd](https://github.com/umbraco/Umbraco.AI/commit/bcc58fdc44178839d78ec4daf7f1a52828827720))
* **prompt,agent:** Rename scope rule components for consistency ([9115f0e](https://github.com/umbraco/Umbraco.AI/commit/9115f0eebc35cf06611d3792bad921d67038d6fb))
* **prompt:** Enhance preview modal with improved copy UX and layout ([16e990e](https://github.com/umbraco/Umbraco.AI/commit/16e990e3d914b5e4a2838ec7529a618e1646d41f))
* **prompt:** Polish preview modal UI and layout ([4df8d77](https://github.com/umbraco/Umbraco.AI/commit/4df8d7775b2b5ac9f9dd6357d3e7ff1093beb780))
* **prompt:** Remove scope description from availability view ([2bd692f](https://github.com/umbraco/Umbraco.AI/commit/2bd692f806195810adb01bdc3368969c9e9c36fb))
* **prompt:** Remove unused copied state from preview modal ([ff82757](https://github.com/umbraco/Umbraco.AI/commit/ff82757ff50e6390b8715b9ed6db0d4568dd451e))

## [1.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.0.0...Umbraco.AI.Prompt@1.1.0) (2026-02-10)

### feat

* **core,agent,prompt:** Add alias existence API endpoints ([f48d7e9](https://github.com/umbraco/Umbraco.AI/commit/f48d7e9eb8218fee27adbb8bec00ed74c0c897ff))
* **core,agent,prompt:** Add visual error indicators for duplicate alias validation ([cdc56f0](https://github.com/umbraco/Umbraco.AI/commit/cdc56f0ea9f394a6acbbe7e8f43cd12bfbee4a65))
* **prompt,agent:** Add required validation to instructions fields ([c4716d2](https://github.com/umbraco/Umbraco.AI/commit/c4716d234900fdca6088447e7b9b2bc5ee16c6c6))
* **prompt:** Add getPromptById method to data source ([e91f532](https://github.com/umbraco/Umbraco.AI/commit/e91f532bae70376d239d3c3aef869cdaeceb2b55))
* **prompt:** Add PromptManifestEntry interface ([9e91ed6](https://github.com/umbraco/Umbraco.AI/commit/9e91ed6f521037980b4248c8a253a28fe75dfad9))
* **prompt:** Add validation to Prompt workspace ([313d1bd](https://github.com/umbraco/Umbraco.AI/commit/313d1bde2f74e85d2e2302ca73027bd2f3948b3c))

### fix

* **agent, prompt, openai:** fix validation states for required backoffice fields (#33) ([4c31e25](https://github.com/umbraco/Umbraco.AI/commit/4c31e255a68aa281787feb760d172586599cff3c)), closes [#33](https://github.com/umbraco/Umbraco.AI/issues/33)
* **core,agent,prompt:** Add checkValidity() to trigger visual validation state ([b1dc012](https://github.com/umbraco/Umbraco.AI/commit/b1dc0129791129e28becc7b8ff9165d72e628000))
* **core,agent,prompt:** Escape hyphen in regex pattern ([49092af](https://github.com/umbraco/Umbraco.AI/commit/49092afef2ce95239bbc33cd748df9d5fdb37fbd))
* **core,agent,prompt:** Fix validation blocking by calling checkValidity() method ([1766901](https://github.com/umbraco/Umbraco.AI/commit/1766901e5e308235aed721bdbfc90d84e3c07fd5))
* **core,agent,prompt:** Fix validation issues from code review ([5984276](https://github.com/umbraco/Umbraco.AI/commit/5984276e463b7dccd625edf1181c4c950b6555a7))
* **core,agent,prompt:** Properly block save on duplicate alias via validation messages ([908d1c8](https://github.com/umbraco/Umbraco.AI/commit/908d1c8592755e08a88e92ef0e246b0783479da5))
* **core,agent,prompt:** Use setCustomValidity for visual error display ([346f0e8](https://github.com/umbraco/Umbraco.AI/commit/346f0e8ad04776c0b39c67d39695ce00962c7520))
* **prompt:** Fix TypeScript compilation errors ([f12955a](https://github.com/umbraco/Umbraco.AI/commit/f12955a06e998d3adb61fbcf449f1da668809728))
* **prompt:** Fixed prompt package being too liberal with the umbraco-marketplace tag ([93280bc](https://github.com/umbraco/Umbraco.AI/commit/93280bcb1f0fd6c0a413aaf1aca684dc56e6125f))
* **prompt:** Prevent registrar from being garbage collected ([84947cd](https://github.com/umbraco/Umbraco.AI/commit/84947cd9a7542dc1f491c63ea06dca39fe4d071d))
* **prompt:** Properly unregister deleted prompts from registry ([74894a0](https://github.com/umbraco/Umbraco.AI/commit/74894a01d7ff5dad6c9fd3f3e111bc28feb85069))

### refactor

* **agent,prompt:** Standardize alias pattern to lowercase only ([297513c](https://github.com/umbraco/Umbraco.AI/commit/297513c66d05cbf2516950086a281a8c7dac35cc))
* **prompt:** Implement observable state in repository ([136eebb](https://github.com/umbraco/Umbraco.AI/commit/136eebb8d666dbbfd88cbb669cfadd6421f170f4))
* **prompt:** Simplify controller to thin sync layer ([a5adbf6](https://github.com/umbraco/Umbraco.AI/commit/a5adbf6dbd49dce3d2fcc59248c9421600b115d1))
* **prompt:** Simplify registration model construction ([b262251](https://github.com/umbraco/Umbraco.AI/commit/b262251d83f73b63c9d94362d05c96c0418b11c5))

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt@1.0.0...Umbraco.AI.Prompt@1.0.1) (2026-02-04)

### Bug Fixes

* **prompt:** Fixed prompt package being too liberal with the umbraco-marketplace tag ([93280bc](https://github.com/umbraco/Umbraco.AI/commit/93280bcb1f0fd6c0a413aaf1aca684dc56e6125f))

## [1.0.0] - 2026-02-03

Initial release.

[1.0.0]: https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Prompt@1.0.0
