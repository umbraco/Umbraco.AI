# Changelog - Umbraco.AI.Google

All notable changes to Umbraco.AI.Google will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@19.0.1...Umbraco.AI.Google@19.1.0) (2026-12-21)

### feat

* **google:** Send PDFs to Gemini 1.5 and later models natively instead of converting them to text (#886) ([215c214](https://github.com/umbraco/Umbraco.AI/commit/215c214caf1b2351d502350ff1621103428681a8)), closes [#886](https://github.com/umbraco/Umbraco.AI/issues/886)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@19.0.0...Umbraco.AI.Google@19.0.1) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 19.1.0.

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@19.0.0-rc.1...Umbraco.AI.Google@19.0.0) (2026-12-10)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@18.0.5...Umbraco.AI.Google@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.

## [18.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@18.0.4...Umbraco.AI.Google@18.0.5) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@18.0.3...Umbraco.AI.Google@18.0.4) (2026-10-19)

### fix

* **google:** Classify Google API errors instead of reporting a network failure ([2e641d4](https://github.com/umbraco/Umbraco.AI/commit/2e641d4a9ec521313abcad60eeba00c3b5f388ad))
* **google:** Raise the Google.GenAI floor to 1.22.0 so image attachments work with an API key ([827fc48](https://github.com/umbraco/Umbraco.AI/commit/827fc48ad8ff4d6eeb9715147789e32a0b1345b7))

## [18.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@18.0.1...Umbraco.AI.Google@18.0.3) (2026-08-11)

### Internal

* Bump to align with Umbraco.AI 18.3.0.

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@18.0.0...Umbraco.AI.Google@18.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 18.2.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Google@17.0.0...Umbraco.AI.Google@18.0.0) (2026-06-25)

### Internal

* Bump major version to align with Umbraco CMS v18.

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
