# Changelog - Umbraco.AI.MicrosoftFoundry

All notable changes to Umbraco.AI.MicrosoftFoundry will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [18.0.10](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.9...Umbraco.AI.MicrosoftFoundry@18.0.10) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 18.11.0

## [18.0.9](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.8...Umbraco.AI.MicrosoftFoundry@18.0.9) (2026-12-14)

### fix

* **openai,anthropic,openrouter,microsoft-foundry,deepseek,togetherai:** Replace retired defaults ([1eef038](https://github.com/umbraco/Umbraco.AI/commit/1eef038d63c7561642fdcffb864c689a1c6370e9)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846)
* **microsoft-foundry:** Remove settings the default model doesn't support when a caller names no model ([aff9ba2](https://github.com/umbraco/Umbraco.AI/commit/aff9ba21028369492cd4b9703f00ba911a3a8644))

## [18.0.8](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.7...Umbraco.AI.MicrosoftFoundry@18.0.8) (2026-12-02)

### fix

* **microsoft-foundry:** Require ImageSharp 3.2.0 or later (#795) ([c7c458a](https://github.com/umbraco/Umbraco.AI/commit/c7c458aa9cdce4c0c68d86e3dbe864b9045ea22b)), closes [#795](https://github.com/umbraco/Umbraco.AI/issues/795)

## [18.0.7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.6...Umbraco.AI.MicrosoftFoundry@18.0.7) (2026-11-17)

### fix

* **microsoft-foundry:** Report a length finish when a streamed Responses reply is cut off ([2496083](https://github.com/umbraco/Umbraco.AI/commit/2496083598760033bb71382f1da7310d035f5266))
* **microsoft-foundry:** Run Responses API statelessly when chat history is client-managed ([0f22700](https://github.com/umbraco/Umbraco.AI/commit/0f22700261bdcc6e78fd83589b9be5736cd66961)), closes [#716](https://github.com/umbraco/Umbraco.AI/issues/716)

## [18.0.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.5...Umbraco.AI.MicrosoftFoundry@18.0.6) (2026-11-11)

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([90a48ef](https://github.com/umbraco/Umbraco.AI/commit/90a48efc890759fc78f10b0d6eb7b601fcdf2bd8)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

## [18.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.4...Umbraco.AI.MicrosoftFoundry@18.0.5) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.3...Umbraco.AI.MicrosoftFoundry@18.0.4) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 18.6.0.

## [18.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.1...Umbraco.AI.MicrosoftFoundry@18.0.3) (2026-08-11)

### fix

* **microsoft-foundry:** Declare per-model setting support (#287) ([5939914](https://github.com/umbraco/Umbraco.AI/commit/593991439cbe770e69843a1f9c38369f1b006629)), closes [#287](https://github.com/umbraco/Umbraco.AI/issues/287) [#256](https://github.com/umbraco/Umbraco.AI/issues/256) [#265](https://github.com/umbraco/Umbraco.AI/issues/265) [#283](https://github.com/umbraco/Umbraco.AI/issues/283)

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.0...Umbraco.AI.MicrosoftFoundry@18.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 18.2.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.0...Umbraco.AI.MicrosoftFoundry@18.0.0) (2026-06-25)

### Internal

* Bump major version to align with Umbraco CMS v18.

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.2.6...Umbraco.AI.MicrosoftFoundry@17.0.0) (2026-06-22)

### Internal

* Bump major version to align with Umbraco CMS v17.

## [1.2.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.2.5...Umbraco.AI.MicrosoftFoundry@1.2.6) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.2.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.2.4...Umbraco.AI.MicrosoftFoundry@1.2.5) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.2.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.2.2...Umbraco.AI.MicrosoftFoundry@1.2.4) (2026-05-20)

### Internal

* Bump to align with Umbraco.AI 1.12.0.

## [1.2.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.2.0...Umbraco.AI.MicrosoftFoundry@1.2.2) (2026-05-14)

### fix

* **openai,microsoft-foundry:** Adapt to OpenAI 2.10 GetResponsesClient API change ([0a50abc](https://github.com/umbraco/Umbraco.AI/commit/0a50abcd9a76f7c2e8c48b93638ec8a779a0017e))

### Internal

* Bump `Microsoft.Extensions.AI.OpenAI` minimum to 10.6.0.

## [1.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.1.3...Umbraco.AI.MicrosoftFoundry@1.2.0) (2026-03-12)

### feat

* **microsoft-foundry:** Migrate to Azure OpenAI SDK with Entra ID and Responses API (#84) ([3d5bbfe](https://github.com/umbraco/Umbraco.AI/commit/3d5bbfe96a663ed61a9fe0497b41a532cd82494c)), closes [#84](https://github.com/umbraco/Umbraco.AI/issues/84) [#81](https://github.com/umbraco/Umbraco.AI/issues/81)

### fix

* **core,openai,anthropic,google,microsoft-foundry:** Fix graders and update provider packages ([087a132](https://github.com/umbraco/Umbraco.AI/commit/087a1327d18412e64502c0ac780a8b4b2343cbec))
* **microsoft-foundry:** Use raw model names instead of formatted display names ([a7081a7](https://github.com/umbraco/Umbraco.AI/commit/a7081a70665ff5eccc87d3f60e3b04672a747b9a)), closes [#82](https://github.com/umbraco/Umbraco.AI/issues/82)

## [1.1.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.1.2...Umbraco.AI.MicrosoftFoundry@1.1.3) (2026-03-04)

## [1.1.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.1.1...Umbraco.AI.MicrosoftFoundry@1.1.2) (2026-03-02)

## [1.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.1.0...Umbraco.AI.MicrosoftFoundry@1.1.1) (2026-02-17)

### build

* **openai,anthropic,google,microsoft-foundry,amazon:** Add version updates to umbraco-package.json ([46038a4](https://github.com/umbraco/Umbraco.AI/commit/46038a48f0e36c21f2fa50407466f96caec08f41))

## [1.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.0.0...Umbraco.AI.MicrosoftFoundry@1.1.0) (2026-02-10)

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@1.0.0...Umbraco.AI.MicrosoftFoundry@1.0.1) (2026-02-04)

### chore

* **ci:** Add umbraco-marketplace tags to provider packages ([ad8021d](https://github.com/umbraco/Umbraco.AI/commit/ad8021d0e2cd66d25e71d8fef9515f32f85fcf6c))

## [1.0.0] - 2026-02-03

Initial release.

[1.0.0]: https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.MicrosoftFoundry@1.0.0
