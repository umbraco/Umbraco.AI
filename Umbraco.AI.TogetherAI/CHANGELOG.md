# Changelog - Umbraco.AI.TogetherAI

All notable changes to Umbraco.AI.TogetherAI will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.0.9](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@17.0.8...Umbraco.AI.TogetherAI@17.0.9) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 17.11.0

## [17.0.8](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@17.0.7...Umbraco.AI.TogetherAI@17.0.8) (2026-12-14)

### fix

* **openai,anthropic,openrouter,microsoft-foundry,deepseek,togetherai:** Replace retired defaults ([546d60b](https://github.com/umbraco/Umbraco.AI/commit/546d60b7a3489c1aa1a2d6b8d84365dafc124d73)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846) [#870](https://github.com/umbraco/Umbraco.AI/issues/870)
* **togetherai:** Drop settings the default model doesn't support when a caller names no model ([db1c706](https://github.com/umbraco/Umbraco.AI/commit/db1c7060652433013e824d427ba23dc18a0e6b41))

## [17.0.7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@17.0.6...Umbraco.AI.TogetherAI@17.0.7) (2026-12-02)

### fix

* **togetherai:** Require ImageSharp 3.2.0 or later (#796) ([2472583](https://github.com/umbraco/Umbraco.AI/commit/2472583e036de3ce95a2e8913200349cf2ce5045)), closes [#796](https://github.com/umbraco/Umbraco.AI/issues/796)

## [17.0.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@17.0.5...Umbraco.AI.TogetherAI@17.0.6) (2026-11-11)

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([499943a](https://github.com/umbraco/Umbraco.AI/commit/499943a6a886b068c2b5bf48eefa80a13b8d09b8)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

## [17.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@17.0.4...Umbraco.AI.TogetherAI@17.0.5) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 17.7.0.

## [17.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@17.0.3...Umbraco.AI.TogetherAI@17.0.4) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 17.6.0.

## [17.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@17.0.1...Umbraco.AI.TogetherAI@17.0.3) (2026-08-11)

### fix

* **deps:** Raise the minimum Umbraco CMS version to 17.5.0.

## [17.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@17.0.0...Umbraco.AI.TogetherAI@17.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 17.2.0.

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@1.0.6...Umbraco.AI.TogetherAI@17.0.0) (2026-06-22)

### Internal

* Bump major version to align with Umbraco CMS v17.

## [1.0.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@1.0.5...Umbraco.AI.TogetherAI@1.0.6) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@1.0.4...Umbraco.AI.TogetherAI@1.0.5) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@1.0.2...Umbraco.AI.TogetherAI@1.0.4) (2026-05-20)

### Internal

* Bump to align with Umbraco.AI 1.12.0.

## [1.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.TogetherAI@1.0.0...Umbraco.AI.TogetherAI@1.0.2) (2026-05-14)

### Internal

* Bump to align with Umbraco.AI 1.11.0.
* Bump `Microsoft.Extensions.AI.OpenAI` minimum to 10.6.0.

## [1.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.TogetherAI@1.0.0) (2026-05-06)

### feat

* **togetherai:** Add Together AI provider with chat and embedding capabilities ([463252e](https://github.com/umbraco/Umbraco.AI/commit/463252ed3da6122784f2ad7bf72ee9c1d2d7bdc2))
