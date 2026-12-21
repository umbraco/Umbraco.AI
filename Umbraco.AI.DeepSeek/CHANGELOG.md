# Changelog - Umbraco.AI.DeepSeek

All notable changes to Umbraco.AI.DeepSeek will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@19.0.1...Umbraco.AI.DeepSeek@19.0.2) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 19.2.0

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@19.0.0...Umbraco.AI.DeepSeek@19.0.1) (2026-12-14)

### fix

* Replace the retired default chat model with `deepseek-flash` ([45b6cc0](https://github.com/umbraco/Umbraco.AI/commit/45b6cc07fcf15f3ac204700533f82a34bcd35310)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846) [#870](https://github.com/umbraco/Umbraco.AI/issues/870)
* Declare the default model to Umbraco.AI, so settings it rejects (such as temperature) are removed when a caller names no model ([e426453](https://github.com/umbraco/Umbraco.AI/commit/e4264536fc707f917d6499bdc84834b7a56f353a))

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@19.0.0-rc.1...Umbraco.AI.DeepSeek@19.0.0) (2026-12-10)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@18.0.5...Umbraco.AI.DeepSeek@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([aefca39](https://github.com/umbraco/Umbraco.AI/commit/aefca3953e5461473960b02a1a9a13c4a59fb05e)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

## [18.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@18.0.4...Umbraco.AI.DeepSeek@18.0.5) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@18.0.3...Umbraco.AI.DeepSeek@18.0.4) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 18.6.0.

## [18.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@18.0.1...Umbraco.AI.DeepSeek@18.0.3) (2026-08-11)

### Internal

* Bump to align with Umbraco.AI 18.3.0.

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@18.0.0...Umbraco.AI.DeepSeek@18.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 18.2.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@17.0.0...Umbraco.AI.DeepSeek@18.0.0) (2026-06-25)

### Internal

* Bump major version to align with Umbraco CMS v18.

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@1.0.6...Umbraco.AI.DeepSeek@17.0.0) (2026-06-22)

### Internal

* Bump major version to align with Umbraco CMS v17.

## [1.0.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@1.0.5...Umbraco.AI.DeepSeek@1.0.6) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@1.0.4...Umbraco.AI.DeepSeek@1.0.5) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@1.0.2...Umbraco.AI.DeepSeek@1.0.4) (2026-05-20)

### Internal

* Bump to align with Umbraco.AI 1.12.0.

## [1.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.DeepSeek@1.0.0...Umbraco.AI.DeepSeek@1.0.2) (2026-05-14)

### Internal

* Bump to align with Umbraco.AI 1.11.0.
* Bump `Microsoft.Extensions.AI.OpenAI` minimum to 10.6.0.

## [1.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.DeepSeek@1.0.0) (2026-05-06)

### feat

* **deepseek:** Add DeepSeek AI provider ([cf015fe](https://github.com/umbraco/Umbraco.AI/commit/cf015fe509e31db6516e237e34d7b13c3005e5bb))
