# Changelog - Umbraco.AI.Cloudflare

All notable changes to Umbraco.AI.Cloudflare will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@17.0.2...Umbraco.AI.Cloudflare@17.1.0) (2026-12-21)

### feat

* **cloudflare:** Add a Chat capability for Workers AI models (v17) (#803), thanks to [@Jeavon](https://github.com/Jeavon) ([19eeb1a](https://github.com/umbraco/Umbraco.AI/commit/19eeb1ae8e59bef4b238d3621f68da8c1415a093)), closes [#803](https://github.com/umbraco/Umbraco.AI/issues/803)

## [17.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@17.0.1...Umbraco.AI.Cloudflare@17.0.2) (2026-12-14)

### fix

* **cloudflare:** Drop settings the default model doesn't support when a caller names no model ([db1c706](https://github.com/umbraco/Umbraco.AI/commit/db1c7060652433013e824d427ba23dc18a0e6b41))

## [17.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@17.0.0...Umbraco.AI.Cloudflare@17.0.1) (2026-12-02)

### fix

* **cloudflare:** Require ImageSharp 3.2.0 or later (#796) ([2472583](https://github.com/umbraco/Umbraco.AI/commit/2472583e036de3ce95a2e8913200349cf2ce5045)), closes [#796](https://github.com/umbraco/Umbraco.AI/issues/796)

## [17.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Cloudflare@17.0.0) (2026-11-03)

### feat

* **cloudflare:** Add the Cloudflare AI provider, connecting the Clairic model for typed value extraction through Umbraco.AI's experimental Extraction capability (requires the `Umbraco:AI:Experimental:Extraction` feature flag) ([8b63527](https://github.com/umbraco/Umbraco.AI/commit/8b63527dd6968582d72e216308922d7f582d0754))
