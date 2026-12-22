# Changelog - Umbraco.AI.Alibaba

All notable changes to Umbraco.AI.Alibaba will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [18.0.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@18.0.5...Umbraco.AI.Alibaba@18.0.6) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 18.11.0

## [18.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@18.0.4...Umbraco.AI.Alibaba@18.0.5) (2026-12-14)

### fix

* **alibaba:** Remove settings the default model doesn't support when a caller names no model ([aff9ba2](https://github.com/umbraco/Umbraco.AI/commit/aff9ba21028369492cd4b9703f00ba911a3a8644))

## [18.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@18.0.3...Umbraco.AI.Alibaba@18.0.4) (2026-12-02)

### fix

* **alibaba:** Require ImageSharp 3.2.0 or later (#795) ([c7c458a](https://github.com/umbraco/Umbraco.AI/commit/c7c458aa9cdce4c0c68d86e3dbe864b9045ea22b)), closes [#795](https://github.com/umbraco/Umbraco.AI/issues/795)

## [18.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Alibaba@18.0.2...Umbraco.AI.Alibaba@18.0.3) (2026-11-11)

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([90a48ef](https://github.com/umbraco/Umbraco.AI/commit/90a48efc890759fc78f10b0d6eb7b601fcdf2bd8)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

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