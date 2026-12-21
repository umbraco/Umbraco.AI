# Changelog - Umbraco.AI.Deploy

All notable changes to Umbraco.AI.Deploy will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@19.0.1...Umbraco.AI.Deploy@19.1.0) (2026-12-21)

### feat

* **deploy:** Transfer the personal context and agent memory settings with AI settings (#851) ([ec38976](https://github.com/umbraco/Umbraco.AI/commit/ec38976e1d6c55bda5973a61a63d1ac3610a88ef)), closes [#851](https://github.com/umbraco/Umbraco.AI/issues/851)

### fix

* **deploy:** Keep every context from a multiple AI Context Picker on transfer (#898) ([8d3a540](https://github.com/umbraco/Umbraco.AI/commit/8d3a540d209c4a459af50e29166e1b39dd31509f)), closes [#898](https://github.com/umbraco/Umbraco.AI/issues/898) [#891](https://github.com/umbraco/Umbraco.AI/issues/891) [#893](https://github.com/umbraco/Umbraco.AI/issues/893) [#893](https://github.com/umbraco/Umbraco.AI/issues/893)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@19.0.0...Umbraco.AI.Deploy@19.0.1) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 19.1.0.

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@19.0.0-rc.1...Umbraco.AI.Deploy@19.0.0) (2026-12-10)

### ⚠ BREAKING CHANGES

* **deploy,agent-deploy,prompt-deploy:** Remove the UDI type registration components. Entity types are registered by the composers.

### feat

* **deploy,agent-deploy,prompt-deploy:** Add Deploy queue and export actions for the BackOfficeOnly edition ([f911400](https://github.com/umbraco/Umbraco.AI/commit/f9114001f67468949f42df63b4adc3acfbd7231d))

### Internal

* Built on Umbraco CMS 19.0.0 and Umbraco Deploy 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@18.4.0...Umbraco.AI.Deploy@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19, Umbraco Deploy 19 and .NET 11.
* **deploy:** `UmbracoAIDeployComponent` no longer takes an `IDiskEntityService` constructor parameter. Deploy 19 removed the method it was used for; disk entity types are now registered by the composer through `DeployEntityTypesOptions`.

### Notes

* On SQLite, give Umbraco.AI its own database (the `umbracoAIDbDSN` connection string) when using Deploy. With one shared SQLite file, a Deploy import can fail with "database is locked".

## [18.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@18.3.1...Umbraco.AI.Deploy@18.4.0) (2026-11-03)

### feat

* **deploy:** Carry the default Extraction profile in Deploy settings ([d294a08](https://github.com/umbraco/Umbraco.AI/commit/d294a0843cf259950b7df88788ddb76bfc2538bf))

## [18.3.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@18.3.0...Umbraco.AI.Deploy@18.3.1) (2026-10-26)

### fix

* **deploy:** Handle sensitive settings consistently on export and import ([2c9486e](https://github.com/umbraco/Umbraco.AI/commit/2c9486e028b25a191038b4746a1830ebaf5fac3e))

## [18.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@18.2.0...Umbraco.AI.Deploy@18.3.0) (2026-10-19)

### feat

* **deploy:** Deploy the default Decision profile setting ([9e7c1c5](https://github.com/umbraco/Umbraco.AI/commit/9e7c1c50e13c62c14d5702fd79be9cadb96843e9))

### fix

* **core,deploy:** Validate default profile capabilities when saving settings ([0c2c310](https://github.com/umbraco/Umbraco.AI/commit/0c2c310c011aa910d9454b6f18bb76aa620f4796))
* **deploy,prompt-deploy,agent-deploy:** Declare referenced contexts as deploy dependencies ([ef4974d](https://github.com/umbraco/Umbraco.AI/commit/ef4974d7d8146cbceecac13510b3f9667fd4303f))
* **deploy:** Keep context resource and guardrail rule Ids across environments ([f206c61](https://github.com/umbraco/Umbraco.AI/commit/f206c61e2e765044fb594f870179fe57109f9fc4))

## [18.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@18.1.0...Umbraco.AI.Deploy@18.2.0) (2026-10-05)

### feat

* **settings,agent-ui,prompt,deploy:** Add a setting to control the AI disclosure notice ([c292e59](https://github.com/umbraco/Umbraco.AI/commit/c292e59f84a17a88d5f2b6caf4c12b1e4e1e3817))

## [18.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@18.0.2...Umbraco.AI.Deploy@18.1.0) (2026-08-11)

### fix

* Sensitive field follow-ups: non-string crash, dead Deploy condition (#299) ([cf71a45](https://github.com/umbraco/Umbraco.AI/commit/cf71a45074258fea1b33a3403d304d3bfef431e1)), closes [#299](https://github.com/umbraco/Umbraco.AI/issues/299)

## [18.0.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@18.0.1...Umbraco.AI.Deploy@18.0.2) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 18.2.0.

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@18.0.0...Umbraco.AI.Deploy@18.0.1) (2026-07-06)

### fix

* **deploy:** Deploy capability-specific profile settings and default profiles ([5a3fa19](https://github.com/umbraco/Umbraco.AI/commit/5a3fa19409aa6a222c0430c9d8a3c65d7b234d74))

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Deploy@17.0.0...Umbraco.AI.Deploy@18.0.0) (2026-06-25)

### Internal

* Bump major version to align with Umbraco CMS v18.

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
