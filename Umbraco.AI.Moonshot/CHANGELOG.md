# Changelog - Umbraco.AI.Moonshot

All notable changes to Umbraco.AI.Moonshot will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [18.0.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Moonshot@18.0.5...Umbraco.AI.Moonshot@18.0.6) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 18.11.0

## [18.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Moonshot@18.0.4...Umbraco.AI.Moonshot@18.0.5) (2026-12-14)

### fix

* **moonshot:** Remove settings the default model doesn't support when a caller names no model ([aff9ba2](https://github.com/umbraco/Umbraco.AI/commit/aff9ba21028369492cd4b9703f00ba911a3a8644))

## [18.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Moonshot@18.0.3...Umbraco.AI.Moonshot@18.0.4) (2026-12-02)

### fix

* **moonshot:** Require ImageSharp 3.2.0 or later (#795) ([c7c458a](https://github.com/umbraco/Umbraco.AI/commit/c7c458aa9cdce4c0c68d86e3dbe864b9045ea22b)), closes [#795](https://github.com/umbraco/Umbraco.AI/issues/795)

## [18.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Moonshot@18.0.2...Umbraco.AI.Moonshot@18.0.3) (2026-11-11)

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([90a48ef](https://github.com/umbraco/Umbraco.AI/commit/90a48efc890759fc78f10b0d6eb7b601fcdf2bd8)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

## [18.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Moonshot@18.0.1...Umbraco.AI.Moonshot@18.0.2) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Moonshot@18.0.0...Umbraco.AI.Moonshot@18.0.1) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 18.6.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Moonshot@18.0.0) (2026-09-14)

### feat

* **moonshot:** Add Moonshot AI provider ([c398172](https://github.com/umbraco/Umbraco.AI/commit/c398172b99ca4d0dbd4b319a05d000fa01ec6d81))

### fix

* **moonshot:** Strip temperature from Kimi requests, only 1.0 is accepted ([134285f](https://github.com/umbraco/Umbraco.AI/commit/134285faf5f78bf07313c5edeaca12e307380bdb))