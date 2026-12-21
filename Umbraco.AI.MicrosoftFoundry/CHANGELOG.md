# Changelog - Umbraco.AI.MicrosoftFoundry

All notable changes to Umbraco.AI.MicrosoftFoundry will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.0.10](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.9...Umbraco.AI.MicrosoftFoundry@17.0.10) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 17.11.0

## [17.0.9](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.8...Umbraco.AI.MicrosoftFoundry@17.0.9) (2026-12-14)

### fix

* **openai,anthropic,openrouter,microsoft-foundry,deepseek,togetherai:** Replace retired defaults ([546d60b](https://github.com/umbraco/Umbraco.AI/commit/546d60b7a3489c1aa1a2d6b8d84365dafc124d73)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846) [#870](https://github.com/umbraco/Umbraco.AI/issues/870)
* **microsoft-foundry:** Drop settings the default model doesn't support when a caller names no model ([db1c706](https://github.com/umbraco/Umbraco.AI/commit/db1c7060652433013e824d427ba23dc18a0e6b41))

## [17.0.8](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.7...Umbraco.AI.MicrosoftFoundry@17.0.8) (2026-12-02)

### fix

* **microsoft-foundry:** Require ImageSharp 3.2.0 or later (#796) ([2472583](https://github.com/umbraco/Umbraco.AI/commit/2472583e036de3ce95a2e8913200349cf2ce5045)), closes [#796](https://github.com/umbraco/Umbraco.AI/issues/796)

## [17.0.7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.6...Umbraco.AI.MicrosoftFoundry@17.0.7) (2026-11-17)

### fix

* **microsoft-foundry:** Report a length finish when a streamed Responses reply is cut off ([3381c54](https://github.com/umbraco/Umbraco.AI/commit/3381c54351821f636e170bbef15f141f662a39ad))
* **microsoft-foundry:** Run Responses API statelessly when chat history is client-managed ([6644f9e](https://github.com/umbraco/Umbraco.AI/commit/6644f9efb509be582fd6c0a2be9cd93152c6b687)), closes [#716](https://github.com/umbraco/Umbraco.AI/issues/716)

## [17.0.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.5...Umbraco.AI.MicrosoftFoundry@17.0.6) (2026-11-11)

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([499943a](https://github.com/umbraco/Umbraco.AI/commit/499943a6a886b068c2b5bf48eefa80a13b8d09b8)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

## [17.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.4...Umbraco.AI.MicrosoftFoundry@17.0.5) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 17.7.0.

## [17.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.3...Umbraco.AI.MicrosoftFoundry@17.0.4) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 17.6.0.

## [17.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.1...Umbraco.AI.MicrosoftFoundry@17.0.3) (2026-08-11)

### fix

* **deps:** Raise the minimum Umbraco CMS version to 17.5.0.
* **microsoft-foundry:** Declare per-model setting support (#288) ([7ff304e](https://github.com/umbraco/Umbraco.AI/commit/7ff304e0a0e2e2ee98e8f95dc745e28ed6ce5120)), closes [#288](https://github.com/umbraco/Umbraco.AI/issues/288) [#256](https://github.com/umbraco/Umbraco.AI/issues/256) [#267](https://github.com/umbraco/Umbraco.AI/issues/267) [#284](https://github.com/umbraco/Umbraco.AI/issues/284)

## [17.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@17.0.0...Umbraco.AI.MicrosoftFoundry@17.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 17.2.0.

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
