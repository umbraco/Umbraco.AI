# Changelog - Umbraco.AI.Prompt.Deploy

All notable changes to Umbraco.AI.Prompt.Deploy will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@19.0.1...Umbraco.AI.Prompt.Deploy@19.1.0) (2026-12-21)

### feat

* **prompt-deploy:** Transfer each prompt's personal context switch (#851) ([ec38976](https://github.com/umbraco/Umbraco.AI/commit/ec38976e1d6c55bda5973a61a63d1ac3610a88ef)), closes [#851](https://github.com/umbraco/Umbraco.AI/issues/851)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@19.0.0...Umbraco.AI.Prompt.Deploy@19.0.1) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 19.1.0.

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@19.0.0-rc.1...Umbraco.AI.Prompt.Deploy@19.0.0) (2026-12-10)

### ⚠ BREAKING CHANGES

* **deploy,agent-deploy,prompt-deploy:** Remove the UDI type registration components. Entity types are registered by the composers.

### feat

* **core,agent,prompt,automate,agent-deploy,prompt-deploy,copilot-workspace:** Granular permissions (#805) ([d7fe168](https://github.com/umbraco/Umbraco.AI/commit/d7fe168530eb367876942d6805113655bdbe0cb1)), closes [#805](https://github.com/umbraco/Umbraco.AI/issues/805) [#779](https://github.com/umbraco/Umbraco.AI/issues/779)
* **deploy,agent-deploy,prompt-deploy:** Add Deploy queue and export actions for the BackOfficeOnly edition ([f911400](https://github.com/umbraco/Umbraco.AI/commit/f9114001f67468949f42df63b4adc3acfbd7231d))
* Make knowledge sets opt-in per agent and prompt (v19) (#848) ([192e4e6](https://github.com/umbraco/Umbraco.AI/commit/192e4e6d11afc6188ded79cb76a6e43869c2636c)), closes [#848](https://github.com/umbraco/Umbraco.AI/issues/848) [#849](https://github.com/umbraco/Umbraco.AI/issues/849)

### Internal

* Built on Umbraco CMS 19.0.0 and Umbraco Deploy 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@18.0.5...Umbraco.AI.Prompt.Deploy@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19, Umbraco Deploy 19 and .NET 11.
* **prompt-deploy:** `UmbracoAIPromptDeployComponent` no longer takes an `IDiskEntityService` constructor parameter. Deploy 19 removed the method it was used for; disk entity types are now registered by the composer through `DeployEntityTypesOptions`.

## [18.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@18.0.4...Umbraco.AI.Prompt.Deploy@18.0.5) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI.Deploy 18.4.0.

## [18.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@18.0.3...Umbraco.AI.Prompt.Deploy@18.0.4) (2026-10-19)

### fix

* **deploy,prompt-deploy,agent-deploy:** Declare referenced contexts as deploy dependencies ([ef4974d](https://github.com/umbraco/Umbraco.AI/commit/ef4974d7d8146cbceecac13510b3f9667fd4303f))

## [18.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@18.0.1...Umbraco.AI.Prompt.Deploy@18.0.3) (2026-08-11)

### Internal

* Bump to align with Umbraco.AI.Deploy 18.1.0.

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@18.0.0...Umbraco.AI.Prompt.Deploy@18.0.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI.Prompt 18.2.0.

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@17.0.0...Umbraco.AI.Prompt.Deploy@18.0.0) (2026-06-25)

### Internal

* Bump major version to align with Umbraco CMS v18.

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@1.0.1...Umbraco.AI.Prompt.Deploy@17.0.0) (2026-06-22)

### Internal

* Bump major version to align with Umbraco CMS v17.

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@1.0.0-beta2...Umbraco.AI.Prompt.Deploy@1.0.1) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@1.0.0-beta2...Umbraco.AI.Prompt.Deploy@1.0.0) (2026-05-14)

### Notes

First stable 1.0.0 release.

## [1.0.0-beta2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Prompt.Deploy@1.0.0-beta1...Umbraco.AI.Prompt.Deploy@1.0.0-beta2) (2026-04-16)

### feat

* **prompt-deploy:** Add guardrail Deploy support to prompt artifact and connector ([0527502](https://github.com/umbraco/Umbraco.AI/commit/05275020))

## [1.0.0-beta1](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Prompt.Deploy@1.0.0-beta1) (2026-03-02)

### Added
- Initial release of Umbraco.AI.Prompt.Deploy
- Prompt template deployment
- Profile dependency resolution
- Scope deployment (content types, properties)
- Tag preservation
- Context reference deployment (future)
