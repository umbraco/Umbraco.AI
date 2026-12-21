# Changelog - Umbraco.AI.MicrosoftFoundry

All notable changes to Umbraco.AI.MicrosoftFoundry will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@19.0.1...Umbraco.AI.MicrosoftFoundry@19.0.2) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 19.2.0

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@19.0.0...Umbraco.AI.MicrosoftFoundry@19.0.1) (2026-12-14)

### fix

* Replace the expiring default chat model with `gpt-5.1` ([45b6cc0](https://github.com/umbraco/Umbraco.AI/commit/45b6cc07fcf15f3ac204700533f82a34bcd35310)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846) [#870](https://github.com/umbraco/Umbraco.AI/issues/870)
* Declare the default model to Umbraco.AI, so settings it rejects (such as temperature) are removed when a caller names no model ([e426453](https://github.com/umbraco/Umbraco.AI/commit/e4264536fc707f917d6499bdc84834b7a56f353a))

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@19.0.0-rc.1...Umbraco.AI.MicrosoftFoundry@19.0.0) (2026-12-10)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.MicrosoftFoundry@18.0.5...Umbraco.AI.MicrosoftFoundry@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.

### fix

* **microsoft-foundry:** Report a length finish when a streamed Responses reply is cut off ([24f0ab1](https://github.com/umbraco/Umbraco.AI/commit/24f0ab107912aa57f705357ef1c8e3cfc5127263))
* **microsoft-foundry:** Run Responses API statelessly when chat history is client-managed ([fa179f0](https://github.com/umbraco/Umbraco.AI/commit/fa179f0e2a3a534115adb8a534329ffb5c3c8380)), closes [#716](https://github.com/umbraco/Umbraco.AI/issues/716)
* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([aefca39](https://github.com/umbraco/Umbraco.AI/commit/aefca3953e5461473960b02a1a9a13c4a59fb05e)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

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
