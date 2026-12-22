# Changelog - Umbraco.AI.OpenAI

All notable changes to Umbraco.AI.OpenAI will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [18.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.5...Umbraco.AI.OpenAI@18.4.0) (2026-12-21)

### feat

* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#889) ([81a4c3d](https://github.com/umbraco/Umbraco.AI/commit/81a4c3d732bbf2dd0f7b8153fc116e49d90cf9c4)), closes [#889](https://github.com/umbraco/Umbraco.AI/issues/889) [#884](https://github.com/umbraco/Umbraco.AI/issues/884)

## [18.3.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.4...Umbraco.AI.OpenAI@18.3.5) (2026-12-14)

### fix

* **openai,anthropic,openrouter,microsoft-foundry,deepseek,togetherai:** Replace retired defaults ([1eef038](https://github.com/umbraco/Umbraco.AI/commit/1eef038d63c7561642fdcffb864c689a1c6370e9)), closes [#846](https://github.com/umbraco/Umbraco.AI/issues/846)
* **openai:** Remove settings the default model doesn't support when a caller names no model ([aff9ba2](https://github.com/umbraco/Umbraco.AI/commit/aff9ba21028369492cd4b9703f00ba911a3a8644))

## [18.3.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.3...Umbraco.AI.OpenAI@18.3.4) (2026-12-02)

### fix

* **openai:** Require ImageSharp 3.2.0 or later (#795) ([c7c458a](https://github.com/umbraco/Umbraco.AI/commit/c7c458aa9cdce4c0c68d86e3dbe864b9045ea22b)), closes [#795](https://github.com/umbraco/Umbraco.AI/issues/795)

## [18.3.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.2...Umbraco.AI.OpenAI@18.3.3) (2026-11-11)

### fix

* Stop OpenAI SDK providers retrying an out-of-credit reply 3 times ([90a48ef](https://github.com/umbraco/Umbraco.AI/commit/90a48efc890759fc78f10b0d6eb7b601fcdf2bd8)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

## [18.3.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.1...Umbraco.AI.OpenAI@18.3.2) (2026-11-03)

### Internal

* Bump to align with Umbraco.AI 18.7.0.

## [18.3.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.0...Umbraco.AI.OpenAI@18.3.1) (2026-10-19)

### fix

* **openai:** Preserve extended reasoning effort selections ([b59891f](https://github.com/umbraco/Umbraco.AI/commit/b59891f6bc91d7ab63c5854e23a17ee083a893ed))
* **openai:** Support GPT-6 Luna reasoning effort ([60dfcc4](https://github.com/umbraco/Umbraco.AI/commit/60dfcc4b5845d6f7883338a953f6045fa2a3174f))

## [18.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.0-rc.4...Umbraco.AI.OpenAI@18.3.0) (2026-10-01)

### fix

* **openai:** Report a length finish when a streamed response is cut off ([069d587](https://github.com/umbraco/Umbraco.AI/commit/069d5877a64cdd79348f01af144b54f4d97e1894)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)

## [18.3.0-rc.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.0-rc.3...Umbraco.AI.OpenAI@18.3.0-rc.4) (2026-09-16)

## [18.2.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.2.0...Umbraco.AI.OpenAI@18.2.1) (2026-09-24)

### fix

* **openai:** Report a length finish when a streamed response is cut off ([069d587](https://github.com/umbraco/Umbraco.AI/commit/069d5877a64cdd79348f01af144b54f4d97e1894)), closes [#414](https://github.com/umbraco/Umbraco.AI/issues/414)

## [18.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.1.2...Umbraco.AI.OpenAI@18.2.0) (2026-08-11)

## [18.3.0-rc.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.0-rc.2...Umbraco.AI.OpenAI@18.3.0-rc.3) (2026-09-08)

## [18.3.0-rc.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.3.0-rc.1...Umbraco.AI.OpenAI@18.3.0-rc.2) (2026-08-21)

## [18.3.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.2.0...Umbraco.AI.OpenAI@18.3.0-rc.1) (2026-08-11)

### feat

* **openai,agent,core:** Run OpenAI statelessly when caller manages chat history ([db1b689](https://github.com/umbraco/Umbraco.AI/commit/db1b689d86cd14ce62dbed3f1f3e5c48ce86854a))

## [18.1.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.1.1...Umbraco.AI.OpenAI@18.1.2) (2026-07-28)

### fix

* **anthropic,openai,amazon:** Drop sampling parameters on models that reject them (#265) ([7a01ed7](https://github.com/umbraco/Umbraco.AI/commit/7a01ed7d8cc35bf35c59660a7ec1e3ff58035256)), closes [#265](https://github.com/umbraco/Umbraco.AI/issues/265)

## [18.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.1.0...Umbraco.AI.OpenAI@18.1.1) (2026-07-27)

### Internal

* Bump to align with Umbraco.AI 18.2.0.

## [18.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@18.0.0...Umbraco.AI.OpenAI@18.1.0) (2026-07-06)

### feat

* **imagegeneration:** Add experimental image generation capability ([26ae394](https://github.com/umbraco/Umbraco.AI/commit/26ae3948de8cecc3e9409aa058add2176ceba391)), closes [#206](https://github.com/umbraco/Umbraco.AI/issues/206) [#195](https://github.com/umbraco/Umbraco.AI/issues/195)

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.OpenAI@17.0.0...Umbraco.AI.OpenAI@18.0.0) (2026-06-25)

### Internal

* Bump major version to align with Umbraco CMS v18.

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
