# Changelog - Umbraco.AI.Google

All notable changes to Umbraco.AI.Google will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@17.0.7...Umbraco.AI.Google@17.1.0) (2026-12-21)

### feat

* **google:** Declare which file types the models can read, so PDFs fall back to text where a model can't read them (#885) ([16abc27](https://github.com/umbraco/Umbraco.AI/commit/16abc27302815c86c80e47b44e1216f5326343d7)), closes [#885](https://github.com/umbraco/Umbraco.AI/issues/885) [#883](https://github.com/umbraco/Umbraco.AI/issues/883)

## [17.0.7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@17.0.6...Umbraco.AI.Google@17.0.7) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 17.10.0

## [17.0.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@17.0.5...Umbraco.AI.Google@17.0.6) (2026-12-02)

### fix

* **google:** Require ImageSharp 3.2.0 or later (#796) ([2472583](https://github.com/umbraco/Umbraco.AI/commit/2472583e036de3ce95a2e8913200349cf2ce5045)), closes [#796](https://github.com/umbraco/Umbraco.AI/issues/796)

## [17.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@17.0.4...Umbraco.AI.Google@17.0.5) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 17.7.0.

## [17.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@17.0.3...Umbraco.AI.Google@17.0.4) (2026-10-19)

### fix

* **google:** Classify Google API errors instead of reporting a network failure ([37b7fd4](https://github.com/umbraco/Umbraco.AI/commit/37b7fd46c117bcafe84ce3be1fa298d02e04d30c))
* **google:** Raise the Google.GenAI floor to 1.22.0 so image attachments work with an API key ([c46a3f0](https://github.com/umbraco/Umbraco.AI/commit/c46a3f0795088871b3b81ee66f28c6d6c5923f38))

## [17.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@17.0.1...Umbraco.AI.Google@17.0.3) (2026-08-11)

### fix

* **deps:** Raise the minimum Umbraco CMS version to 17.5.0.

## [17.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@17.0.0...Umbraco.AI.Google@17.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 17.2.0.

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.11...Umbraco.AI.Google@17.0.0) (2026-06-22)

### Internal

* Bump major version to align with Umbraco CMS v17.

## [1.1.11](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.10...Umbraco.AI.Google@1.1.11) (2026-06-04)

### fix

* **google:** Bump Google.GenAI minimum to 1.8.0 to resolve M.E.AI breaking change ([c13b876](https://github.com/umbraco/Umbraco.AI/commit/c13b876cbaa094772e839b1943c0e3614a5b73c1)), closes [#183](https://github.com/umbraco/Umbraco.AI/issues/183)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.1.10](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.9...Umbraco.AI.Google@1.1.10) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.1.9](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.7...Umbraco.AI.Google@1.1.9) (2026-05-20)

### Internal

* Bump to align with Umbraco.AI 1.12.0.

## [1.1.7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.5...Umbraco.AI.Google@1.1.7) (2026-05-14)

### Internal

* Bump to align with Umbraco.AI 1.11.0.

## [1.1.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.4...Umbraco.AI.Google@1.1.5) (2026-04-08)

### fix

* **core,openai,anthropic,google,microsoft-foundry:** Fix graders and update provider packages ([087a132](https://github.com/umbraco/Umbraco.AI/commit/087a1327d18412e64502c0ac780a8b4b2343cbec))
## [1.1.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.3...Umbraco.AI.Google@1.1.4) (2026-03-04)

## [1.1.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.2...Umbraco.AI.Google@1.1.3) (2026-03-04)

### fix

* **google:** Replace hardcoded model list with dynamic API discovery ([52809a0](https://github.com/umbraco/Umbraco.AI/commit/52809a08e0d5638e2cce7ade2d7afca457bbbc13)), closes [#72](https://github.com/umbraco/Umbraco.AI/issues/72)

## [1.1.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.1...Umbraco.AI.Google@1.1.2) (2026-03-02)

## [1.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.1.0...Umbraco.AI.Google@1.1.1) (2026-02-17)

### build

* **openai,anthropic,google,microsoft-foundry,amazon:** Add version updates to umbraco-package.json ([46038a4](https://github.com/umbraco/Umbraco.AI/commit/46038a48f0e36c21f2fa50407466f96caec08f41))

## [1.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.0.0...Umbraco.AI.Google@1.1.0) (2026-02-10)

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@1.0.0...Umbraco.AI.Google@1.0.1) (2026-02-04)

### chore

* **ci:** Add umbraco-marketplace tags to provider packages ([ad8021d](https://github.com/umbraco/Umbraco.AI/commit/ad8021d0e2cd66d25e71d8fef9515f32f85fcf6c))

## [1.0.0] - 2026-02-03

Initial release.

[1.0.0]: https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Google@1.0.0
