# Changelog - Umbraco.AI.TypeSafe

All notable changes to Umbraco.AI.TypeSafe will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@17.0.3...Umbraco.AI.TypeSafe@17.1.0) (2026-12-21)

### Breaking (experimental API)

* `TypeSafeDecisionClient` no longer implements `Umbraco.AI.Core.Decision.IAIDecisionClient`, which was marked `[Experimental]` and has been removed in favour of Microsoft.Extensions.AI's `IDecisionClient`

### feat

* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#890) ([a0f4a2a](https://github.com/umbraco/Umbraco.AI/commit/a0f4a2a066b334b687f537cd19c01c2a5557969c)), closes [#890](https://github.com/umbraco/Umbraco.AI/issues/890) [#884](https://github.com/umbraco/Umbraco.AI/issues/884)

## [17.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@17.0.2...Umbraco.AI.TypeSafe@17.0.3) (2026-12-14)

### fix

* **typesafe:** Drop settings the default model doesn't support when a caller names no model ([db1c706](https://github.com/umbraco/Umbraco.AI/commit/db1c7060652433013e824d427ba23dc18a0e6b41))

## [17.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@17.0.1...Umbraco.AI.TypeSafe@17.0.2) (2026-12-02)

### fix

* **typesafe:** Require ImageSharp 3.2.0 or later (#796) ([2472583](https://github.com/umbraco/Umbraco.AI/commit/2472583e036de3ce95a2e8913200349cf2ce5045)), closes [#796](https://github.com/umbraco/Umbraco.AI/issues/796)

## [17.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@17.0.0...Umbraco.AI.TypeSafe@17.0.1) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 17.7.0.

## [17.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.TypeSafe@17.0.0) (2026-10-19)

### feat

* **typesafe:** Add the TypeSafe AI provider, connecting Jev for typed yes/no, pick-one and score answers through the experimental Decision capability (requires Umbraco.AI 17.6.0 and the `Umbraco:AI:Experimental:Decision` feature flag) ([6c338c2](https://github.com/umbraco/Umbraco.AI/commit/6c338c247273031ba7677db632729d2789fc0157)), closes [#419](https://github.com/umbraco/Umbraco.AI/issues/419)
* **typesafe:** Send Decision requests to Jev as one batched call ([25ec28d](https://github.com/umbraco/Umbraco.AI/commit/25ec28d27f1f544a3f2efd455a09e7bda1d1ce70))
