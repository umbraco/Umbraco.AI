# Changelog - Umbraco.AI.TypeSafe

All notable changes to Umbraco.AI.TypeSafe will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [18.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@18.0.3...Umbraco.AI.TypeSafe@18.1.0) (2026-12-21)

### Breaking (experimental API)

* `TypeSafeDecisionClient` no longer implements `Umbraco.AI.Core.Decision.IAIDecisionClient`, which was marked `[Experimental]` and has been removed in favour of Microsoft.Extensions.AI's `IDecisionClient`

### feat

* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#889) ([81a4c3d](https://github.com/umbraco/Umbraco.AI/commit/81a4c3d732bbf2dd0f7b8153fc116e49d90cf9c4)), closes [#889](https://github.com/umbraco/Umbraco.AI/issues/889) [#884](https://github.com/umbraco/Umbraco.AI/issues/884)

## [18.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@18.0.2...Umbraco.AI.TypeSafe@18.0.3) (2026-12-14)

### fix

* **typesafe:** Remove settings the default model doesn't support when a caller names no model ([aff9ba2](https://github.com/umbraco/Umbraco.AI/commit/aff9ba21028369492cd4b9703f00ba911a3a8644))

## [18.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@18.0.1...Umbraco.AI.TypeSafe@18.0.2) (2026-12-02)

### fix

* **typesafe:** Require ImageSharp 3.2.0 or later (#795) ([c7c458a](https://github.com/umbraco/Umbraco.AI/commit/c7c458aa9cdce4c0c68d86e3dbe864b9045ea22b)), closes [#795](https://github.com/umbraco/Umbraco.AI/issues/795)

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@18.0.0...Umbraco.AI.TypeSafe@18.0.1) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.TypeSafe@18.0.0) (2026-10-19)

### feat

* **typesafe:** Add the TypeSafe AI provider, connecting Jev for typed yes/no, pick-one and score decisions through Umbraco.AI's experimental Decision capability (requires the `Umbraco:AI:Experimental:Decision` feature flag) ([d0229d0](https://github.com/umbraco/Umbraco.AI/commit/d0229d01b83671ea1cbbaba8077b6e9f15b14f76))
