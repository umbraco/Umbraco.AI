# Changelog - Umbraco.AI.Alibaba

All notable changes to Umbraco.AI.Alibaba will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@19.0.1...Umbraco.AI.Alibaba@19.0.2) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 19.2.0

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@19.0.0...Umbraco.AI.Alibaba@19.0.1) (2026-12-14)

### fix

* Declare the default model to Umbraco.AI, so settings it rejects (such as temperature) are removed when a caller names no model ([e426453](https://github.com/umbraco/Umbraco.AI/commit/e4264536fc707f917d6499bdc84834b7a56f353a))

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@19.0.0-rc.1...Umbraco.AI.Alibaba@19.0.0) (2026-12-10)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@18.0.2...Umbraco.AI.Alibaba@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([aefca39](https://github.com/umbraco/Umbraco.AI/commit/aefca3953e5461473960b02a1a9a13c4a59fb05e)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

## [18.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@18.0.1...Umbraco.AI.Alibaba@18.0.2) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@18.0.0...Umbraco.AI.Alibaba@18.0.1) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 18.6.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Alibaba@18.0.0) (2026-09-14)

### feat

* **alibaba:** Add Alibaba Cloud (Qwen) AI provider ([804f6ed](https://github.com/umbraco/Umbraco.AI/commit/804f6edca7543a72f2612181f14193eaa52fefc5))

### fix

* **alibaba:** Exclude non-chat models surfaced by the qwen- prefix ([5d7c69c](https://github.com/umbraco/Umbraco.AI/commit/5d7c69c608b970738130a2159d91827d5212eed0))