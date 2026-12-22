# Changelog - Umbraco.AI.Cloudflare

All notable changes to Umbraco.AI.Cloudflare will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [18.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@18.0.2...Umbraco.AI.Cloudflare@18.1.0) (2026-12-21)

### feat

* **cloudflare:** Add a Chat capability for Workers AI models, with optional AI Gateway routing, contributed by [@Jeavon](https://github.com/Jeavon) (#938) ([dad5d9a](https://github.com/umbraco/Umbraco.AI/commit/dad5d9a660e7bf59bc46566ec29793b7953cb658)), closes [#938](https://github.com/umbraco/Umbraco.AI/issues/938)

## [18.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@18.0.1...Umbraco.AI.Cloudflare@18.0.2) (2026-12-14)

### fix

* **cloudflare:** Remove settings the default model doesn't support when a caller names no model ([aff9ba2](https://github.com/umbraco/Umbraco.AI/commit/aff9ba21028369492cd4b9703f00ba911a3a8644))

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@18.0.0...Umbraco.AI.Cloudflare@18.0.1) (2026-12-02)

### fix

* **cloudflare:** Require ImageSharp 3.2.0 or later (#795) ([c7c458a](https://github.com/umbraco/Umbraco.AI/commit/c7c458aa9cdce4c0c68d86e3dbe864b9045ea22b)), closes [#795](https://github.com/umbraco/Umbraco.AI/issues/795)

## [18.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Cloudflare@18.0.0) (2026-11-03)

### feat

* **cloudflare:** Add the Cloudflare AI provider, connecting the Clairic model for typed value extraction through Umbraco.AI's experimental Extraction capability (requires the `Umbraco:AI:Experimental:Extraction` feature flag) ([dc7e88f](https://github.com/umbraco/Umbraco.AI/commit/dc7e88f33804e70d7d03259117c5eed99ad89deb))
