# Changelog - Umbraco.AI.TypeSafe

All notable changes to Umbraco.AI.TypeSafe will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@19.0.1...Umbraco.AI.TypeSafe@19.1.0) (2026-12-21)

### Breaking (experimental API)

* `TypeSafeDecisionClient` no longer implements `Umbraco.AI.Core.Decision.IAIDecisionClient`, which was marked `[Experimental]` and has been removed in favour of Microsoft.Extensions.AI's `IDecisionClient`

### feat

* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#884) ([ff71f9a](https://github.com/umbraco/Umbraco.AI/commit/ff71f9acf824bf05205465160ccb0814a5d63286)), closes [#884](https://github.com/umbraco/Umbraco.AI/issues/884)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@19.0.0...Umbraco.AI.TypeSafe@19.0.1) (2026-12-14)

### fix

* Declare the default model to Umbraco.AI, so settings it rejects (such as temperature) are removed when a caller names no model ([e426453](https://github.com/umbraco/Umbraco.AI/commit/e4264536fc707f917d6499bdc84834b7a56f353a))

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@19.0.0-rc.1...Umbraco.AI.TypeSafe@19.0.0) (2026-12-10)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@18.0.1...Umbraco.AI.TypeSafe@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TypeSafe@18.0.0...Umbraco.AI.TypeSafe@18.0.1) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.TypeSafe@18.0.0) (2026-10-19)

### feat

* **typesafe:** Add the TypeSafe AI provider, connecting Jev for typed yes/no, pick-one and score decisions through Umbraco.AI's experimental Decision capability (requires the `Umbraco:AI:Experimental:Decision` feature flag) ([d0229d0](https://github.com/umbraco/Umbraco.AI/commit/d0229d01b83671ea1cbbaba8077b6e9f15b14f76))
