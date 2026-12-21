# Changelog - Umbraco.AI.Anthropic

All notable changes to Umbraco.AI.Anthropic will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@19.0.1...Umbraco.AI.Anthropic@19.1.0) (2026-12-21)

### feat

* **anthropic:** Send PDFs to models that read them natively instead of converting them to text (#886) ([215c214](https://github.com/umbraco/Umbraco.AI/commit/215c214caf1b2351d502350ff1621103428681a8)), closes [#886](https://github.com/umbraco/Umbraco.AI/issues/886)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@19.0.0...Umbraco.AI.Anthropic@19.0.1) (2026-12-14)

### fix

* Replace the retired default chat model with `claude-sonnet-5-5` ([45b6cc0](https://github.com/umbraco/Umbraco.AI/commit/45b6cc07fcf15f3ac204700533f82a34bcd35310)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846) [#870](https://github.com/umbraco/Umbraco.AI/issues/870)
* Declare the default model to Umbraco.AI, so settings it rejects (such as temperature) are removed when a caller names no model ([e426453](https://github.com/umbraco/Umbraco.AI/commit/e4264536fc707f917d6499bdc84834b7a56f353a))

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@19.0.0-rc.1...Umbraco.AI.Anthropic@19.0.0) (2026-12-10)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@18.1.4...Umbraco.AI.Anthropic@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.
* **anthropic:** Moves to the Anthropic SDK 13.
* **anthropic:** Temperature, top_p and top_k are no longer sent for any Claude model (API version 2026-10-21 removed them). Saved values are kept but ignored, and the editor hides those fields.

### fix

* **anthropic:** Say the account is out of credit when the balance is too low ([7fa4e81](https://github.com/umbraco/Umbraco.AI/commit/7fa4e8190ff524c0ed37a815425951d26a0dc678)), closes [#702](https://github.com/umbraco/Umbraco.AI/issues/702)
* **core,openai,anthropic:** Use single-select dropdowns for single-choice settings ([a03e1a1](https://github.com/umbraco/Umbraco.AI/commit/a03e1a131ef99735593c81c82728ed7f2f4f79c5))

## [18.1.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@18.1.3...Umbraco.AI.Anthropic@18.1.4) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.1.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@18.1.2...Umbraco.AI.Anthropic@18.1.3) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 18.6.0.

## [18.1.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@18.1.1...Umbraco.AI.Anthropic@18.1.2) (2026-09-30)

<!-- Umbraco.AI.Anthropic@18.1.1 was already tagged/published from dev with a different fix set
     (see the section below) before this branch's own 18.1.1 was ready -- retargeted to 18.1.2 to
     avoid two different builds claiming the same version number. -->

### fix

* **agent,anthropic:** Stop the volatile runtime context from poisoning the cached prompt prefix ([5b48997](https://github.com/umbraco/Umbraco.AI/commit/5b48997a283d6dd63fc45b7f5fa0081c17cd89a9)), closes [#382](https://github.com/umbraco/Umbraco.AI/issues/382)
* **anthropic:** Raise default max tokens so thinking models are not cut off ([49f35aa](https://github.com/umbraco/Umbraco.AI/commit/49f35aa137c1127b3b9d7a644927de81a6d34d1c)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)

### refactor

* **agent,anthropic:** Carry the volatile prompt as a trailing message, not via Instructions ([8d11d0d](https://github.com/umbraco/Umbraco.AI/commit/8d11d0d6fcfcb1c03c7e15eb0b37bc9855e99aa4))

## [18.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@18.1.0...Umbraco.AI.Anthropic@18.1.1) (2026-09-24)

### fix

* **anthropic:** Raise default max tokens so thinking models are not cut off ([3d500cc](https://github.com/umbraco/Umbraco.AI/commit/3d500cc89274c809804dbd5b2a78576182d23417)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)

## [18.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@18.0.2...Umbraco.AI.Anthropic@18.1.0) (2026-08-11)

### feat

* **core,anthropic,frontend:** Add Anthropic prompt caching and cached-token reporting (#295) ([47547fb](https://github.com/umbraco/Umbraco.AI/commit/47547fbbb5d21c9c22b4edae2361dbf4bd3a35fa)), closes [#295](https://github.com/umbraco/Umbraco.AI/issues/295) [#291](https://github.com/umbraco/Umbraco.AI/issues/291)
* **core,openai,anthropic,amazon,frontend:** Enforce per-model declarations in core (#283) ([529f2a5](https://github.com/umbraco/Umbraco.AI/commit/529f2a57d1ad5c2b5a7b937d4ceb115125216180)), closes [#283](https://github.com/umbraco/Umbraco.AI/issues/283)
* **core,openai,anthropic:** Add provider-declared, model-aware capability settings (#269) ([3f370c5](https://github.com/umbraco/Umbraco.AI/commit/3f370c56e6428cda88f667d09b5807b9fe675b94)), closes [#269](https://github.com/umbraco/Umbraco.AI/issues/269)

### fix

* **core,anthropic,openai:** Read the cached input tokens every adapter already reports ([464d9f4](https://github.com/umbraco/Umbraco.AI/commit/464d9f47033ee6d0e6d78b633ce94a816c3e9328)), closes [#291](https://github.com/umbraco/Umbraco.AI/issues/291)
* **core,frontend,openai,anthropic,amazon:** Give temperature a real unset state (#273) ([f4a4d67](https://github.com/umbraco/Umbraco.AI/commit/f4a4d673810a8a96982eabe2328b0da5e6b69904)), closes [#273](https://github.com/umbraco/Umbraco.AI/issues/273) [#256](https://github.com/umbraco/Umbraco.AI/issues/256) [#269](https://github.com/umbraco/Umbraco.AI/issues/269) [#266](https://github.com/umbraco/Umbraco.AI/issues/266)

## [18.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@18.0.1...Umbraco.AI.Anthropic@18.0.2) (2026-07-28)

### fix

* **anthropic,openai,amazon:** Drop sampling parameters on models that reject them (#265) ([7a01ed7](https://github.com/umbraco/Umbraco.AI/commit/7a01ed7d8cc35bf35c59660a7ec1e3ff58035256)), closes [#265](https://github.com/umbraco/Umbraco.AI/issues/265)

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@18.0.0...Umbraco.AI.Anthropic@18.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 18.2.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Anthropic@17.0.0...Umbraco.AI.Anthropic@18.0.0) (2026-06-25)

### Internal

* Bump major version to align with Umbraco CMS v18.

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
