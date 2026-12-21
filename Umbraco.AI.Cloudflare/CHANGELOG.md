# Changelog - Umbraco.AI.Cloudflare

All notable changes to Umbraco.AI.Cloudflare will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@19.0.1...Umbraco.AI.Cloudflare@19.1.0) (2026-12-21)

### feat

* **cloudflare:** Add a Chat capability for Workers AI models, with optional AI Gateway routing, contributed by [@Jeavon](https://github.com/Jeavon) (#939) ([3f023d9](https://github.com/umbraco/Umbraco.AI/commit/3f023d9568b51973b01193a730ca0f4d80ffcdfb)), closes [#939](https://github.com/umbraco/Umbraco.AI/issues/939)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@19.0.0...Umbraco.AI.Cloudflare@19.0.1) (2026-12-14)

### fix

* Declare the default model to Umbraco.AI, so settings it rejects (such as temperature) are removed when a caller names no model ([e426453](https://github.com/umbraco/Umbraco.AI/commit/e4264536fc707f917d6499bdc84834b7a56f353a))

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@19.0.0-rc.1...Umbraco.AI.Cloudflare@19.0.0) (2026-12-10)

### Internal

* Built on Umbraco CMS 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Cloudflare@18.0.0...Umbraco.AI.Cloudflare@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19 and .NET 11.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Cloudflare@18.0.0) (2026-11-03)

### feat

* **cloudflare:** Add the Cloudflare AI provider, connecting the Clairic model for typed value extraction through Umbraco.AI's experimental Extraction capability (requires the `Umbraco:AI:Experimental:Extraction` feature flag) ([dc7e88f](https://github.com/umbraco/Umbraco.AI/commit/dc7e88f33804e70d7d03259117c5eed99ad89deb))
