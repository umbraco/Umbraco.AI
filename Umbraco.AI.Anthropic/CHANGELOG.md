# Changelog - Umbraco.AI.Anthropic

All notable changes to Umbraco.AI.Anthropic will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.1.7...Umbraco.AI.Anthropic@17.2.0) (2026-12-21)

### feat

* **anthropic:** Declare which file types the models can read, so PDFs fall back to text where a model can't read them (#885) ([16abc27](https://github.com/umbraco/Umbraco.AI/commit/16abc27302815c86c80e47b44e1216f5326343d7)), closes [#885](https://github.com/umbraco/Umbraco.AI/issues/885) [#883](https://github.com/umbraco/Umbraco.AI/issues/883)

## [17.1.7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.1.6...Umbraco.AI.Anthropic@17.1.7) (2026-12-14)

### fix

* **openai,anthropic,openrouter,microsoft-foundry,deepseek,togetherai:** Replace retired defaults ([546d60b](https://github.com/umbraco/Umbraco.AI/commit/546d60b7a3489c1aa1a2d6b8d84365dafc124d73)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846) [#870](https://github.com/umbraco/Umbraco.AI/issues/870)
* **anthropic:** Drop settings the default model doesn't support when a caller names no model ([db1c706](https://github.com/umbraco/Umbraco.AI/commit/db1c7060652433013e824d427ba23dc18a0e6b41))

## [17.1.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.1.5...Umbraco.AI.Anthropic@17.1.6) (2026-12-02)

### fix

* **anthropic:** Require ImageSharp 3.2.0 or later (#796) ([2472583](https://github.com/umbraco/Umbraco.AI/commit/2472583e036de3ce95a2e8913200349cf2ce5045)), closes [#796](https://github.com/umbraco/Umbraco.AI/issues/796)

## [17.1.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.1.4...Umbraco.AI.Anthropic@17.1.5) (2026-11-11)

### fix

* **anthropic:** Say the account is out of credit when the balance is too low ([31023af](https://github.com/umbraco/Umbraco.AI/commit/31023af24cb8e623f347067cd7fa815f9f6ae789)), closes [#702](https://github.com/umbraco/Umbraco.AI/issues/702)

## [17.1.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.1.3...Umbraco.AI.Anthropic@17.1.4) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 17.7.0.

## [17.1.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.1.2...Umbraco.AI.Anthropic@17.1.3) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 17.6.0.

## [17.1.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.1.1...Umbraco.AI.Anthropic@17.1.2) (2026-09-30)

<!-- Umbraco.AI.Anthropic@17.1.1 was already tagged/published from dev with a different fix set
     (see the section below) before this branch's own 17.1.1 was ready -- retargeted to 17.1.2 to
     avoid two different builds claiming the same version number. -->

### fix

* **agent,anthropic:** Stop the volatile runtime context from poisoning the cached prompt prefix ([a3d37fc](https://github.com/umbraco/Umbraco.AI/commit/a3d37fc877e36d34c2d99dd1d0cd4941acac866b))
* **anthropic:** Raise default max tokens so thinking models are not cut off ([19c227f](https://github.com/umbraco/Umbraco.AI/commit/19c227f8428993fa150ec8d7f3cefc6d7cd7087c)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)

## [17.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.1.0...Umbraco.AI.Anthropic@17.1.1) (2026-09-24)

### fix

* **anthropic:** Raise default max tokens so thinking models are not cut off ([0b295d6](https://github.com/umbraco/Umbraco.AI/commit/0b295d60d1c3e92401dc146afc6a5ab6461e1e29)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.0.2...Umbraco.AI.Anthropic@17.1.0) (2026-08-11)

### feat

* **core,anthropic,frontend:** Add Anthropic prompt caching and cached-token reporting (v17 backport) (#296) ([42fe957](https://github.com/umbraco/Umbraco.AI/commit/42fe957f4e350ff7d83ea8e791d53ac54207c982)), closes [#296](https://github.com/umbraco/Umbraco.AI/issues/296) [#295](https://github.com/umbraco/Umbraco.AI/issues/295) [#291](https://github.com/umbraco/Umbraco.AI/issues/291)
* **core,openai,anthropic,amazon,frontend:** Enforce per-model declarations in core [v17 backport] (#284) ([6c6ff0e](https://github.com/umbraco/Umbraco.AI/commit/6c6ff0effa14b232b0126e7957c1a08d9ab2f49e)), closes [#284](https://github.com/umbraco/Umbraco.AI/issues/284)
* **core,openai,anthropic:** Add provider-declared, model-aware capability settings (#270) ([a86199d](https://github.com/umbraco/Umbraco.AI/commit/a86199da8612ca03939ec7297934177f201861ef)), closes [#270](https://github.com/umbraco/Umbraco.AI/issues/270) [#269](https://github.com/umbraco/Umbraco.AI/issues/269)

### fix

* **deps:** Raise the minimum Umbraco CMS version to 17.5.0.
* **core,anthropic,openai:** Read the cached input tokens adapters already report (v17 backport) ([40e0f34](https://github.com/umbraco/Umbraco.AI/commit/40e0f3443114bda9cd1082468df554d8e686b65e)), closes [#291](https://github.com/umbraco/Umbraco.AI/issues/291)
* **core,frontend,openai,anthropic,amazon:** Give temperature a real unset state (#274) ([38de95d](https://github.com/umbraco/Umbraco.AI/commit/38de95db9f4c29f702f122faa868e24c5cafa93b)), closes [#274](https://github.com/umbraco/Umbraco.AI/issues/274) [#256](https://github.com/umbraco/Umbraco.AI/issues/256) [#269](https://github.com/umbraco/Umbraco.AI/issues/269) [#266](https://github.com/umbraco/Umbraco.AI/issues/266)

## [17.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.0.1...Umbraco.AI.Anthropic@17.0.2) (2026-07-28)

### fix

* **anthropic,openai,amazon:** Drop sampling parameters on models that reject them (#267) ([6066b04](https://github.com/umbraco/Umbraco.AI/commit/6066b040ba1d6beb491c5daf04466dc4dcfa5c00)), closes [#267](https://github.com/umbraco/Umbraco.AI/issues/267)

## [17.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.0.0...Umbraco.AI.Anthropic@17.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 17.2.0.

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.3.6...Umbraco.AI.Anthropic@17.0.0) (2026-06-22)

### fix

* **providers, agent, anthropic:** Classify provider errors for friendly chat messages ([8f71209](https://github.com/umbraco/Umbraco.AI/commit/8f712099ca3479774e7d011152ed93276642e8dd)), closes [#174](https://github.com/umbraco/Umbraco.AI/issues/174) [#174](https://github.com/umbraco/Umbraco.AI/issues/174)
* **providers, agent, anthropic:** Route error classification through per-provider client decorators ([3c9b8d6](https://github.com/umbraco/Umbraco.AI/commit/3c9b8d655e87219927e33dee921e057392fd13e7)), closes [#174](https://github.com/umbraco/Umbraco.AI/issues/174)

## [1.3.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.3.5...Umbraco.AI.Anthropic@1.3.6) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.3.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.3.4...Umbraco.AI.Anthropic@1.3.5) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.3.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.3.2...Umbraco.AI.Anthropic@1.3.4) (2026-05-20)

### Internal

* Bump to align with Umbraco.AI 1.12.0.

## [1.3.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.3.0...Umbraco.AI.Anthropic@1.3.2) (2026-05-14)

### Internal

* Bump to align with Umbraco.AI 1.11.0.
* Bump `Anthropic` SDK minimum to 12.20.1.

## [1.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.2.2...Umbraco.AI.Anthropic@1.3.0) (2026-04-08)

### feat

* **core,prompt,anthropic:** Add structured output via M.E.AI and fix prompt display ([d267d2d](https://github.com/umbraco/Umbraco.AI/commit/d267d2d8cbcd6c7e9d42efb6e8ae32092e5582f1))

### fix

* **core,openai,anthropic,google,microsoft-foundry:** Fix graders and update provider packages ([087a132](https://github.com/umbraco/Umbraco.AI/commit/087a1327d18412e64502c0ac780a8b4b2343cbec))

## [1.2.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.2.2...Umbraco.AI.Anthropic@1.2.3) (2026-03-16)

### fix

* **core,openai,anthropic,google,microsoft-foundry:** Fix graders and update provider packages ([087a132](https://github.com/umbraco/Umbraco.AI/commit/087a1327d18412e64502c0ac780a8b4b2343cbec))

## [1.2.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.2.1...Umbraco.AI.Anthropic@1.2.2) (2026-03-04)

## [1.2.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.2.0...Umbraco.AI.Anthropic@1.2.1) (2026-03-02)

## [1.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.1.0...Umbraco.AI.Anthropic@1.2.0) (2026-02-17)

### build

* **openai,anthropic,google,microsoft-foundry,amazon:** Add version updates to umbraco-package.json ([46038a4](https://github.com/umbraco/Umbraco.AI/commit/46038a48f0e36c21f2fa50407466f96caec08f41))

## [1.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.0.0...Umbraco.AI.Anthropic@1.1.0) (2026-02-10)

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@1.0.0...Umbraco.AI.Anthropic@1.0.1) (2026-02-04)

### chore

* **ci:** Add umbraco-marketplace tags to provider packages ([ad8021d](https://github.com/umbraco/Umbraco.AI/commit/ad8021d0e2cd66d25e71d8fef9515f32f85fcf6c))

## [1.0.0] - 2026-02-03

Initial release.

[1.0.0]: https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Anthropic@1.0.0
