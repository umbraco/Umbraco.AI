# Changelog - Umbraco.AI.Search

All notable changes to Umbraco.AI.Search will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@19.0.1...Umbraco.AI.Search@19.0.2) (2026-12-21)

### fix

* **core,search,agent,prompt,conversations:** Start SQLite write scopes with a write (#927) ([da65ea5](https://github.com/umbraco/Umbraco.AI/commit/da65ea594b186abe6f5a06e1a0b192d2ddbb4488)), closes [#927](https://github.com/umbraco/Umbraco.AI/issues/927) [#892](https://github.com/umbraco/Umbraco.AI/issues/892) [#901](https://github.com/umbraco/Umbraco.AI/issues/901)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@19.0.0...Umbraco.AI.Search@19.0.1) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 19.1.0.

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@19.0.0-rc.1...Umbraco.AI.Search@19.0.0) (2026-12-10)

### feat

* **core,search:** Let the AI find unpublished pages (#839) ([3d4d576](https://github.com/umbraco/Umbraco.AI/commit/3d4d5764f61e9b6f3ee56b4997ad609719a140e3)), closes [#839](https://github.com/umbraco/Umbraco.AI/issues/839) [#832](https://github.com/umbraco/Umbraco.AI/issues/832) [#833](https://github.com/umbraco/Umbraco.AI/issues/833) [#821](https://github.com/umbraco/Umbraco.AI/issues/821)

### fix

* **core,search:** Read culture-variant content in the requested culture (#823) ([8dd3239](https://github.com/umbraco/Umbraco.AI/commit/8dd32391571d06130fdce760ef3288d7c7c08ee1)), closes [#823](https://github.com/umbraco/Umbraco.AI/issues/823) [#821](https://github.com/umbraco/Umbraco.AI/issues/821)
* **core,search:** Record a cancelled AI call as Cancelled, not as an error ([947ea8a](https://github.com/umbraco/Umbraco.AI/commit/947ea8a1a846e2cd0cf22fbaed23d28f54016d23))
* **deps,core,search,agent-ui:** Move to Umbraco CMS 19.0.0-rc4 and Microsoft.Extensions.AI 11 ([da4f3ee](https://github.com/umbraco/Umbraco.AI/commit/da4f3eeb6c69fc0886598c4c1d6dd75b7966019c))

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@18.0.6...Umbraco.AI.Search@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.

### fix

* **core,prompt,agent,conversations,search:** Run database migrations before other packages start ([72f391b](https://github.com/umbraco/Umbraco.AI/commit/72f391ba1e3a6f133b16d673bc487661e6818275))

## [18.0.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@18.0.5...Umbraco.AI.Search@18.0.6) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@18.0.4...Umbraco.AI.Search@18.0.5) (2026-10-26)

### fix

* **search:** Limit semantic search results to what the acting user can access ([3254523](https://github.com/umbraco/Umbraco.AI/commit/3254523b0509cf94eb22620e0e401242f229a6a2))

## [18.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@18.0.3...Umbraco.AI.Search@18.0.4) (2026-10-19)

### Internal

* Bump to align with Umbraco.AI 18.6.0.

## [18.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@18.0.1...Umbraco.AI.Search@18.0.3) (2026-08-11)

### Internal

* Bump to align with Umbraco.AI 18.3.0.

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@18.0.0...Umbraco.AI.Search@18.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 18.2.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@17.0.0...Umbraco.AI.Search@18.0.0) (2026-07-06)

### fix

* **search, deps:** Target released Umbraco.Cms.Search 18.x and set stable version ([9b2fa8d](https://github.com/umbraco/Umbraco.AI/commit/9b2fa8df5d2b38d4bc93a1b4b4f4822dcaeec0d8))

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@1.0.0...Umbraco.AI.Search@17.0.0) (2026-06-22)

### feat

* **search:** Add usage telemetry provider for CMS telemetry report ([a6fcf20](https://github.com/umbraco/Umbraco.AI/commit/a6fcf20b68f02755f5b683e6e775e9fe36c2a0a3))

## [1.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@1.0.0-beta10...Umbraco.AI.Search@1.0.0) (2026-06-10)

First stable release of Umbraco.AI.Search, built against the stable Umbraco.Cms.Search.Core 1.0.0.

### feat

* **core,agent,prompt,search:** Use dedicated connection for custom AI connection strings ([ca01d98](https://github.com/umbraco/Umbraco.AI/commit/ca01d98c4c76b471c736a47659cfcab99a3733bd)), closes [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)

## [1.0.0-beta10](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@1.0.0-beta9...Umbraco.AI.Search@1.0.0-beta10) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.0.0-beta9](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@1.0.0-beta8...Umbraco.AI.Search@1.0.0-beta9) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.0.0-beta8](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@1.0.0-beta6...Umbraco.AI.Search@1.0.0-beta8) (2026-05-20)

### Internal

* Bump to align with Umbraco.AI 1.12.0.

## [1.0.0-beta6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@1.0.0-beta4...Umbraco.AI.Search@1.0.0-beta6) (2026-05-14)

### Internal

* Bump to align with Umbraco.AI 1.11.0.

## [1.0.0-beta4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@1.0.0-beta3...Umbraco.AI.Search@1.0.0-beta4) (2026-05-06)

### fix

* **search:** Update Umbraco.Cms.Search to 1.0.0-beta.5 ([f18ca81](https://github.com/umbraco/Umbraco.AI/commit/f18ca81eeb2ca4156ed5a0df0c1af921d1c389ff)), closes [#117](https://github.com/umbraco/Umbraco.AI/issues/117)

## [1.0.0-beta3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@1.0.0-beta2...Umbraco.AI.Search@1.0.0-beta3) (2026-04-16)

### fix

* **core,prompt,agent,search:** Fix EF Core migrations failing on startup ([51069e9](https://github.com/umbraco/Umbraco.AI/commit/51069e955c96c4dba4b6cd43aa3634e7d5d5f930)), closes [#121](https://github.com/umbraco/Umbraco.AI/issues/121)

## [1.0.0-beta2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Search@1.0.0-beta1...Umbraco.AI.Search@1.0.0-beta2) (2026-04-08)

* Add custom connection string and per-product migrations history table (#117) ([237e545](https://github.com/umbraco/Umbraco.AI/commit/237e54568f6297a62d9649732735cfd248d25ca9)), closes [#117](https://github.com/umbraco/Umbraco.AI/issues/117) [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)

### fix

* **search:** Remove CMS Search workarounds resolved in beta 3 ([385f5a3](https://github.com/umbraco/Umbraco.AI/commit/385f5a3a486faeb28a4e6e3977af5c50d8a934fa)), closes [umbraco/Umbraco.Cms.Search#108](https://github.com/umbraco/Umbraco.Cms.Search/issues/108)
* **search:** Update indexer and searcher to use builder-based embedding API ([e2c47a1](https://github.com/umbraco/Umbraco.AI/commit/e2c47a182d4516ded18ae81017a078ce8afc7183))

## [1.0.0-beta1](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Search@1.0.0-beta1) (2026-03-26)

### feat

* **search,core:** Add Umbraco.AI.Search semantic vector search package ([dfffb84](https://github.com/umbraco/Umbraco.AI/commit/dfffb848d41449639a965da8cfde833c8c426b50))
