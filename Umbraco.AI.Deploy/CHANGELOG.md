# Changelog - Umbraco.AI.Deploy

All notable changes to Umbraco.AI.Deploy will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.6.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.5.1...Umbraco.AI.Deploy@17.6.0) (2026-12-21)

### feat

* **deploy:** Transfer the personal context switch and add-on settings such as agent memory with AI settings (#850) ([8597ea0](https://github.com/umbraco/Umbraco.AI/commit/8597ea0ddfa5b1b60d0390eb5919ff77a61238fe)), closes [#850](https://github.com/umbraco/Umbraco.AI/issues/850)

### fix

* **deploy:** Keep every context from a multiple AI Context Picker on transfer (#897) ([359e426](https://github.com/umbraco/Umbraco.AI/commit/359e426f2bfc7b0c711d70bc9062d90eb4f85878)), closes [#897](https://github.com/umbraco/Umbraco.AI/issues/897) [#891](https://github.com/umbraco/Umbraco.AI/issues/891) [#893](https://github.com/umbraco/Umbraco.AI/issues/893)

## [17.5.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.5.0...Umbraco.AI.Deploy@17.5.1) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 17.10.0

## [17.5.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.4.0...Umbraco.AI.Deploy@17.5.0) (2026-12-02)

### feat

* **deploy:** Map user groups by alias when importing agent and prompt user group limits (#804) ([1eefe3d](https://github.com/umbraco/Umbraco.AI/commit/1eefe3dcbf2ab4a63a9fbab97b1437ba0107cb09)), closes [#804](https://github.com/umbraco/Umbraco.AI/issues/804)

## [17.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.3.1...Umbraco.AI.Deploy@17.4.0) (2026-11-03)

### feat

* **deploy:** Carry the default Extraction profile in Deploy settings ([ba6c72a](https://github.com/umbraco/Umbraco.AI/commit/ba6c72a944ff73632d3be323afa8da2c758174e2))

## [17.3.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.3.0...Umbraco.AI.Deploy@17.3.1) (2026-10-26)

### fix

* **deploy:** Handle sensitive settings consistently on export and import ([a0f0487](https://github.com/umbraco/Umbraco.AI/commit/a0f0487b237573f52d559f9c14f5d43749a838c8))

## [17.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.2.0...Umbraco.AI.Deploy@17.3.0) (2026-10-19)

### feat

* **core,typesafe,deploy,automate,agent:** Add experimental Decision capability ([6c338c2](https://github.com/umbraco/Umbraco.AI/commit/6c338c247273031ba7677db632729d2789fc0157)), closes [#419](https://github.com/umbraco/Umbraco.AI/issues/419)

### fix

* **core,deploy:** Validate default profile capabilities when saving settings ([026a17d](https://github.com/umbraco/Umbraco.AI/commit/026a17dcc50d2bb843e373e4bb2c8a47bc57a614))
* **deploy,prompt-deploy,agent-deploy:** Declare referenced contexts as deploy dependencies ([c6a6c36](https://github.com/umbraco/Umbraco.AI/commit/c6a6c36bfa4bf9649fa060d228233b91877553ea))
* **deploy:** Keep context resource and guardrail rule Ids across environments ([67b7387](https://github.com/umbraco/Umbraco.AI/commit/67b73874a066a3bc3dba184c2cb80618f64e3317))

## [17.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.1.0...Umbraco.AI.Deploy@17.2.0) (2026-10-05)

### feat

* **settings,agent-ui,prompt,deploy:** Add a setting to control the AI disclosure notice ([88b47bf](https://github.com/umbraco/Umbraco.AI/commit/88b47bfe514728619f741ca1b28711b7b32b2742))

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.0.2...Umbraco.AI.Deploy@17.1.0) (2026-08-11)

### fix

* Sensitive field follow-ups: non-string crash, dead Deploy condition (v17 backport) (#300) ([0b4490a](https://github.com/umbraco/Umbraco.AI/commit/0b4490a11f8a318d9a145a7431e89bb049d7000a)), closes [#300](https://github.com/umbraco/Umbraco.AI/issues/300)

## [17.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.0.1...Umbraco.AI.Deploy@17.0.2) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 17.2.0.

## [17.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.0.0...Umbraco.AI.Deploy@17.0.1) (2026-07-06)

### fix

* **deploy:** Deploy capability-specific profile settings and default profiles ([5251de4](https://github.com/umbraco/Umbraco.AI/commit/5251de47c7bfd547f2af275bb897766ea6f8eb64))

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@1.0.4...Umbraco.AI.Deploy@17.0.0) (2026-06-22)

### Internal

* Bump major version to align with Umbraco CMS v17.

## [1.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@1.0.3...Umbraco.AI.Deploy@1.0.4) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@1.0.2...Umbraco.AI.Deploy@1.0.3) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@1.0.0-beta3...Umbraco.AI.Deploy@1.0.2) (2026-05-20)

### Internal

* Bump to align with Umbraco.AI 1.12.0.

## [1.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@1.0.0-beta3...Umbraco.AI.Deploy@1.0.0) (2026-05-14)

### Notes

First stable 1.0.0 release.

## [1.0.0-beta3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@1.0.0-beta2...Umbraco.AI.Deploy@1.0.0-beta3) (2026-04-08)

### fix

* **deploy:** Add SpeechToText profile settings deserialization ([a6200e5](https://github.com/umbraco/Umbraco.AI/commit/a6200e5caffd3e3d00f302764012e2dd38ad0976))
## [1.0.0-beta2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@1.0.0-beta1...Umbraco.AI.Deploy@1.0.0-beta2) (2026-03-16)

### feat

* **core,deploy:** Add guardrail Deploy support across all Deploy projects ([0527502](https://github.com/umbraco/Umbraco.AI/commit/052750206e2cecf613c686688c6d879edfd4fcf3))
* **core,deploy:** Add guardrail persistence, notifications, versioning, and tests ([c08f9ff](https://github.com/umbraco/Umbraco.AI/commit/c08f9ffd6eb6b5ec77e7e09d214d4cef40857326))

## [1.0.0-beta1](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Deploy@1.0.0-beta1) (2026-03-02)

### build

* **deploy:** Rename deploy add-on packages to follow ecosystem convention ([d8bcb98](https://github.com/umbraco/Umbraco.AI/commit/d8bcb98204f27e1da2340d397d0fbb3188098c2f))

### feat

* **core,deploy:** Add Deploy support for AISettings ([5b16415](https://github.com/umbraco/Umbraco.AI/commit/5b164152cee40ca7a2485a737417148f562c3d5a))
* **deploy,deploy-prompt,deploy-agent:** Add package metadata and documentation ([25fca21](https://github.com/umbraco/Umbraco.AI/commit/25fca21c2e075829d55d01dea4b41a909d9a193b))
* **deploy:** Add components for explicit RegisterDiskEntityType registration ([89880a4](https://github.com/umbraco/Umbraco.AI/commit/89880a4c275b024e10fbed89a14a5106a82b3f4d))

### fix

* **deploy:** Change default IgnoreSensitive to false ([c53ca96](https://github.com/umbraco/Umbraco.AI/commit/c53ca96ffae897728e0e5beae39b513f7377eb85))
* **deploy:** Fix settings accessor mockability and encrypted value filtering ([e93148f](https://github.com/umbraco/Umbraco.AI/commit/e93148f04bcbfc7fb24ff17bf98a827e6be2829e))
* **deploy:** Restore missing artifact models excluded by gitignore ([68b4ac8](https://github.com/umbraco/Umbraco.AI/commit/68b4ac8bf42d32820c551d7f8cb539d09f198a64))

### refactor

* **core,deploy:** Introduce IAIEntity interface to reduce boilerplate ([7b08de1](https://github.com/umbraco/Umbraco.AI/commit/7b08de15fb3faca38a2137902f6b2b2e263fc987))
* **core,deploy:** Remove deletion notifications for AISettings ([674c893](https://github.com/umbraco/Umbraco.AI/commit/674c89385b2079f9e564f7cc3f05bf579d5b2cdf))
* **deploy:** Improve code style and solution structure ([9dc55f3](https://github.com/umbraco/Umbraco.AI/commit/9dc55f3a05843f11f23b2f3402d8f7fe913705a2))
* **deploy:** Remove environment-specific metadata from artifacts ([82d309e](https://github.com/umbraco/Umbraco.AI/commit/82d309eb3eb63da82e7e4a885e038f4687e0bed8))
* **deploy:** Simplify Profile and Settings deployment dependency resolution ([17ec432](https://github.com/umbraco/Umbraco.AI/commit/17ec43267e235a3c67279228c2f883fb593e1c47))
* **deploy:** Simplify profile-dependent entity deployment to single pass ([59be793](https://github.com/umbraco/Umbraco.AI/commit/59be793c2496d38f71ab25cc7795d92f6f5c1613))
* **deploy:** Use user group aliases instead of GUIDs for agent permissions ([8804321](https://github.com/umbraco/Umbraco.AI/commit/88043215ce5142373561a49697a16db8cf32dccc))
