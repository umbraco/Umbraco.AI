# Changelog - Umbraco.AI.OpenRouter

All notable changes to Umbraco.AI.OpenRouter will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenRouter@19.0.1...Umbraco.AI.OpenRouter@19.0.2) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 19.2.0

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenRouter@19.0.0...Umbraco.AI.OpenRouter@19.0.1) (2026-12-14)

### fix

* Replace the expiring default chat model with `openai/gpt-6-luna` ([45b6cc0](https://github.com/umbraco/Umbraco.AI/commit/45b6cc07fcf15f3ac204700533f82a34bcd35310)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846) [#870](https://github.com/umbraco/Umbraco.AI/issues/870)
* Declare the default model to Umbraco.AI, so settings it rejects (such as temperature) are removed when a caller names no model ([e426453](https://github.com/umbraco/Umbraco.AI/commit/e4264536fc707f917d6499bdc84834b7a56f353a))

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenRouter@19.0.0-rc.1...Umbraco.AI.OpenRouter@19.0.0) (2026-12-10)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenRouter@18.0.2...Umbraco.AI.OpenRouter@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([aefca39](https://github.com/umbraco/Umbraco.AI/commit/aefca3953e5461473960b02a1a9a13c4a59fb05e)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

## [18.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenRouter@18.0.1...Umbraco.AI.OpenRouter@18.0.2) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenRouter@18.0.0...Umbraco.AI.OpenRouter@18.0.1) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 18.6.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.OpenRouter@18.0.0) (2026-09-14)

### feat

* **openrouter:** Add OpenRouter AI provider package ([27f52ef](https://github.com/umbraco/Umbraco.AI/commit/27f52ef540078f2027926964a928ac8b85d69e4e))