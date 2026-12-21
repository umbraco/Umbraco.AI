# Changelog - Umbraco.AI.OpenAI

All notable changes to Umbraco.AI.OpenAI will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.5...Umbraco.AI.OpenAI@17.4.0) (2026-12-21)

### feat

* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#890) ([a0f4a2a](https://github.com/umbraco/Umbraco.AI/commit/a0f4a2a066b334b687f537cd19c01c2a5557969c)), closes [#890](https://github.com/umbraco/Umbraco.AI/issues/890) [#884](https://github.com/umbraco/Umbraco.AI/issues/884)
* **openai:** Declare which file types the models can read, so PDFs fall back to text where a model can't read them (#885) ([16abc27](https://github.com/umbraco/Umbraco.AI/commit/16abc27302815c86c80e47b44e1216f5326343d7)), closes [#885](https://github.com/umbraco/Umbraco.AI/issues/885) [#883](https://github.com/umbraco/Umbraco.AI/issues/883)

## [17.3.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.4...Umbraco.AI.OpenAI@17.3.5) (2026-12-14)

### fix

* **openai,anthropic,openrouter,microsoft-foundry,deepseek,togetherai:** Replace retired defaults ([546d60b](https://github.com/umbraco/Umbraco.AI/commit/546d60b7a3489c1aa1a2d6b8d84365dafc124d73)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846) [#870](https://github.com/umbraco/Umbraco.AI/issues/870)
* **openai:** Drop settings the default model doesn't support when a caller names no model ([db1c706](https://github.com/umbraco/Umbraco.AI/commit/db1c7060652433013e824d427ba23dc18a0e6b41))

## [17.3.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.3...Umbraco.AI.OpenAI@17.3.4) (2026-12-02)

### fix

* **openai:** Require ImageSharp 3.2.0 or later (#796) ([2472583](https://github.com/umbraco/Umbraco.AI/commit/2472583e036de3ce95a2e8913200349cf2ce5045)), closes [#796](https://github.com/umbraco/Umbraco.AI/issues/796)

## [17.3.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.2...Umbraco.AI.OpenAI@17.3.3) (2026-11-11)

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([499943a](https://github.com/umbraco/Umbraco.AI/commit/499943a6a886b068c2b5bf48eefa80a13b8d09b8)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

## [17.3.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.1...Umbraco.AI.OpenAI@17.3.2) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 17.7.0.

## [17.3.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.0...Umbraco.AI.OpenAI@17.3.1) (2026-10-19)

### fix

* **openai:** preserve extended reasoning effort selections ([c95e094](https://github.com/umbraco/Umbraco.AI/commit/c95e094828e611f8a6929751ddceb4e782f84ff9))
* **openai:** support GPT-6 Luna reasoning effort ([e73c3c4](https://github.com/umbraco/Umbraco.AI/commit/e73c3c4a2485d38039519c61036bde9b44628de0))

## [17.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.0-rc.4...Umbraco.AI.OpenAI@17.3.0) (2026-10-01)

### fix

* **openai:** Report a length finish when a streamed response is cut off ([b605090](https://github.com/umbraco/Umbraco.AI/commit/b605090218beecabfed7815b68bb57b74e713811)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)

## [17.3.0-rc.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.0-rc.3...Umbraco.AI.OpenAI@17.3.0-rc.4) (2026-09-16)

## [17.2.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.2.0...Umbraco.AI.OpenAI@17.2.1) (2026-09-24)

### fix

* **openai:** Report a length finish when a streamed response is cut off ([b605090](https://github.com/umbraco/Umbraco.AI/commit/b605090218beecabfed7815b68bb57b74e713811)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)

## [17.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.1.2...Umbraco.AI.OpenAI@17.2.0) (2026-08-11)

## [17.3.0-rc.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.0-rc.2...Umbraco.AI.OpenAI@17.3.0-rc.3) (2026-09-08)

## [17.3.0-rc.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.3.0-rc.1...Umbraco.AI.OpenAI@17.3.0-rc.2) (2026-08-21)

## [17.3.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.2.0...Umbraco.AI.OpenAI@17.3.0-rc.1) (2026-08-11)

### feat

* **copilot-workspace:** Add standalone persisted AI chat section (conversations + projects) ([80228f5](https://github.com/umbraco/Umbraco.AI/commit/80228f5cd9a24a30e6a67d13a45faae61a06a3ce))

## [17.1.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.1.1...Umbraco.AI.OpenAI@17.1.2) (2026-07-28)

### fix

* **anthropic,openai,amazon:** Drop sampling parameters on models that reject them (#267) ([6066b04](https://github.com/umbraco/Umbraco.AI/commit/6066b040ba1d6beb491c5daf04466dc4dcfa5c00)), closes [#267](https://github.com/umbraco/Umbraco.AI/issues/267)

## [17.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.1.0...Umbraco.AI.OpenAI@17.1.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 17.2.0.

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.0.0...Umbraco.AI.OpenAI@17.1.0) (2026-07-06)

### feat

* **imagegeneration:** Add experimental image generation capability ([33f9cb1](https://github.com/umbraco/Umbraco.AI/commit/33f9cb1ecc4c46485266095ff9484d492523a5e7)), closes [#195](https://github.com/umbraco/Umbraco.AI/issues/195)

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.2.6...Umbraco.AI.OpenAI@17.0.0) (2026-06-22)

### Internal

* Bump major version to align with Umbraco CMS v17.

## [1.2.6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.2.5...Umbraco.AI.OpenAI@1.2.6) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.2.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.2.4...Umbraco.AI.OpenAI@1.2.5) (2026-06-01)

### Internal

* Bump to align with Umbraco.AI 1.13.0.

## [1.2.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.2.2...Umbraco.AI.OpenAI@1.2.4) (2026-05-20)

### Internal

* Bump to align with Umbraco.AI 1.12.0.

## [1.2.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.2.0...Umbraco.AI.OpenAI@1.2.2) (2026-05-14)

### fix

* **openai,microsoft-foundry:** Adapt to OpenAI 2.10 GetResponsesClient API change ([0a50abc](https://github.com/umbraco/Umbraco.AI/commit/0a50abcd9a76f7c2e8c48b93638ec8a779a0017e))

### Internal

* Bump `Microsoft.Extensions.AI.OpenAI` minimum to 10.6.0.

## [1.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.1.3...Umbraco.AI.OpenAI@1.2.0) (2026-04-08)

### feat

* **openai:** Add OpenAI speech-to-text capability ([d0bccf5](https://github.com/umbraco/Umbraco.AI/commit/d0bccf59948e21255a22e7e06727b2024c1f965c))

### fix

* **core,openai,anthropic,google,microsoft-foundry:** Fix graders and update provider packages ([087a132](https://github.com/umbraco/Umbraco.AI/commit/087a1327d18412e64502c0ac780a8b4b2343cbec))

## [1.1.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.1.3...Umbraco.AI.OpenAI@1.1.4) (2026-03-16)

### fix

* **core,openai,anthropic,google,microsoft-foundry:** Fix graders and update provider packages ([087a132](https://github.com/umbraco/Umbraco.AI/commit/087a1327d18412e64502c0ac780a8b4b2343cbec))

## [1.1.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.1.2...Umbraco.AI.OpenAI@1.1.3) (2026-03-04)

## [1.1.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.1.1...Umbraco.AI.OpenAI@1.1.2) (2026-03-02)

## [1.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.1.0...Umbraco.AI.OpenAI@1.1.1) (2026-02-17)

### build

* **openai,anthropic,google,microsoft-foundry,amazon:** Add version updates to umbraco-package.json ([46038a4](https://github.com/umbraco/Umbraco.AI/commit/46038a48f0e36c21f2fa50407466f96caec08f41))
* **openai:** Regenerate package lock file ([51844a4](https://github.com/umbraco/Umbraco.AI/commit/51844a4ade566c6ae8a8eaeb1a3d77c92fa81a10))

### fix

* **openai:** Fixed incorrectly API usage for Responses API ([8482f91](https://github.com/umbraco/Umbraco.AI/commit/8482f9147e8070ec74eaae303764605097ab2f42))
* **openai:** Migrate to Responses API for GPT-4o compatibility ([cecad4b](https://github.com/umbraco/Umbraco.AI/commit/cecad4bb68f1f91f60a9114654971807c370eba4)), closes [#50](https://github.com/umbraco/Umbraco.AI/issues/50)

## [1.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.0.0...Umbraco.AI.OpenAI@1.1.0) (2026-02-10)

### fix

* **agent, prompt, openai:** fix validation states for required backoffice fields (#33) ([4c31e25](https://github.com/umbraco/Umbraco.AI/commit/4c31e255a68aa281787feb760d172586599cff3c)), closes [#33](https://github.com/umbraco/Umbraco.AI/issues/33)

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@1.0.0...Umbraco.AI.OpenAI@1.0.1) (2026-02-04)

### chore

* **ci:** Add umbraco-marketplace tags to provider packages ([ad8021d](https://github.com/umbraco/Umbraco.AI/commit/ad8021d0e2cd66d25e71d8fef9515f32f85fcf6c))

## [1.0.0](https://github.com/umbraco/Umbraco.AI/compare/...Umbraco.AI.OpenAI@1.0.0) (2026-01-28)

* Disable NBGV build number updates ([0a91e46](https://github.com/umbraco/Umbraco.AI/commit/0a91e46ab8c51b2022244d8f0a5839890ab76a39))
* Align NBGV release refs to shared branches ([d85d468](https://github.com/umbraco/Umbraco.AI/commit/d85d468900fb2321102cc9589a7783efe0e2b0f6))
* Add encryption support for sensitive AIFields using Data Protection API ([2aef55f](https://github.com/umbraco/Umbraco.AI/commit/2aef55f047784a0f2bd74f6d04565742e1ab1bd7))
* Update all package versions to 1.0.0 ([a40144b](https://github.com/umbraco/Umbraco.AI/commit/a40144bee41aafa361a17bce6d7736e7ac4fddb3))
* Add Umbraco Marketplace metadata and readme files ([e1ec6e2](https://github.com/umbraco/Umbraco.AI/commit/e1ec6e2b982c15f5490b0e5fa79337d8b23c08b8))
* Enforce committing the wwwroot folder in providers ([1f8af6e](https://github.com/umbraco/Umbraco.AI/commit/1f8af6e797350463bb407f587d1d65f40ba386cd))
* We don't need to use ConfigureAwait in .NET Core ([e20ab65](https://github.com/umbraco/Umbraco.AI/commit/e20ab65cdcc478a6c6ea41f3e37b08da3609cc96))
* We don't need to use ConfigureAwait in .NET Core ([b228625](https://github.com/umbraco/Umbraco.AI/commit/b228625b3d6cb09f07968fa4a35603b32eeaf337))
* We don't need to use ConfigureAwait in .NET Core ([707c8a8](https://github.com/umbraco/Umbraco.AI/commit/707c8a8b2d0882ec594672c56c8bb19d53f1bccb))
* Add safe web fetch tool for URL content extraction ([677f4c4](https://github.com/umbraco/Umbraco.AI/commit/677f4c4c7dec1d2b36ad38c83a8e2cd364e2cab7))
* Refactor background jobs to use RecurringHostedServiceBase ([18381bf](https://github.com/umbraco/Umbraco.AI/commit/18381bfca1939fcc3fb2f8a5376e522eb11f6524))

### feat

* add conditional project/package references for monorepo ([a1151a3](https://github.com/umbraco/Umbraco.AI/commit/a1151a399c097e461d37e757826f2b2cc3753755))

### fix

* add missing packages to Directory.Packages.props ([aa8e7fa](https://github.com/umbraco/Umbraco.AI/commit/aa8e7fad2bfdf08d36a4bd8213af203452342992))
