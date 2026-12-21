# Changelog - Umbraco.AI.Automate

All notable changes to Umbraco.AI.Automate will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [19.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@19.0.1...Umbraco.AI.Automate@19.1.0) (2026-12-21)

### feat

* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#884) ([ff71f9a](https://github.com/umbraco/Umbraco.AI/commit/ff71f9acf824bf05205465160ccb0814a5d63286)), closes [#884](https://github.com/umbraco/Umbraco.AI/issues/884)

## [19.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@19.0.0...Umbraco.AI.Automate@19.0.1) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 19.1.0.

## [19.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@19.0.0-rc.1...Umbraco.AI.Automate@19.0.0) (2026-12-10)

### feat

* **core,agent,prompt,automate,agent-deploy,prompt-deploy,copilot-workspace:** Granular permissions (#805) ([d7fe168](https://github.com/umbraco/Umbraco.AI/commit/d7fe168530eb367876942d6805113655bdbe0cb1)), closes [#805](https://github.com/umbraco/Umbraco.AI/issues/805) [#779](https://github.com/umbraco/Umbraco.AI/issues/779)

### fix

* **agent,automate:** Don't fire AI Agent Run Failed when the user cancels a run ([a2e1d22](https://github.com/umbraco/Umbraco.AI/commit/a2e1d2275a7ca414e47457ca89f2d900d6b1777d))
* **agent,automate:** Fill AI Agent Run Completed's response for chat runs (#858) ([0464f88](https://github.com/umbraco/Umbraco.AI/commit/0464f883048bd8e04a85b758514ac3b3e1545e48)), closes [#858](https://github.com/umbraco/Umbraco.AI/issues/858)

### Internal

* Built on Umbraco CMS 19.0.0 and Umbraco Automate 19.0.0.

## [19.0.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@18.2.0...Umbraco.AI.Automate@19.0.0-rc.1) (2026-11-12)

### ⚠ BREAKING CHANGES

* Requires Umbraco CMS 19, Umbraco.Automate 19 and .NET 11.
* **automate:** Run AI Agent's "Tool permissions" setting uses the single-choice dropdown (`Umb.PropertyEditorUi.Dropdown.Single`), since the CMS 19 dropdown is always multi-select. Values saved on 18 still load.

### fix

* **automate:** Stop retrying a step when the OpenAI account is out of credit ([8298449](https://github.com/umbraco/Umbraco.AI/commit/8298449f1faecf11e956093784627f52349cff49))
* **core,automate:** Recognise OpenAI's credit_balance_exhausted reply as out of credit ([54fc0eb](https://github.com/umbraco/Umbraco.AI/commit/54fc0ebe7e7eaaa9477e525077f1c63573cb4e8e)), closes [#702](https://github.com/umbraco/Umbraco.AI/issues/702) [#709](https://github.com/umbraco/Umbraco.AI/issues/709) [#720](https://github.com/umbraco/Umbraco.AI/issues/720)

## [18.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@18.1.0...Umbraco.AI.Automate@18.2.0) (2026-11-03)

### feat

* **automate:** Add an Extract Values action that pulls typed values out of text with the experimental Extraction capability (requires the `Umbraco:AI:Experimental:Extraction` feature flag) ([6a2e832](https://github.com/umbraco/Umbraco.AI/commit/6a2e8329c18c177b24cebbd224ab820ad42bd97d))

## [18.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@18.0.1...Umbraco.AI.Automate@18.1.0) (2026-10-19)

### feat

* **automate:** Add a yes/no threshold and send Context as Decision state ([01b794e](https://github.com/umbraco/Umbraco.AI/commit/01b794eb03ad869b9739ccb991c0f8601d9aeba6))
* **automate:** Add an Ask questions Decision action ([b06c518](https://github.com/umbraco/Umbraco.AI/commit/b06c51813d94a707bf2dd237b8666b8c509db5f0))
* **automate:** Add Ask yes/no, pick-one and score AI actions ([60ddc7d](https://github.com/umbraco/Umbraco.AI/commit/60ddc7d8cabd21d2eb3a43459a6c5abface1ca0a))
* **automate:** Let yes/no criteria take values from earlier steps ([ffadc9b](https://github.com/umbraco/Umbraco.AI/commit/ffadc9b51a76d7b4498b4f118b129c64219e9983))
* **core,automate:** Add a key/value list editor for Ask pick-one options ([9c8ea42](https://github.com/umbraco/Umbraco.AI/commit/9c8ea42444272ec723166ba0149525bc2e81cfa7))

### fix

* **automate:** Report AI provider failures with a matching step error category ([62425ee](https://github.com/umbraco/Umbraco.AI/commit/62425eee8fdc2e39ccbada923d209c6314f3b53a))

## [18.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@18.0.1-rc.4...Umbraco.AI.Automate@18.0.1) (2026-10-01)

### feat

* **agent,automate:** Let Run Agent steps make changes that don't need approval ([8b896ee](https://github.com/umbraco/Umbraco.AI/commit/8b896ee8c4fb8a9f15297edf0d19b61f6af20e3f))
* **automate:** Pass media attachments to the Run AI Agent action ([947cdd5](https://github.com/umbraco/Umbraco.AI/commit/947cdd5e17e8f570bdd3677df57c8c748f317cc5)), closes [#443](https://github.com/umbraco/Umbraco.AI/issues/443)

### fix

* **automate:** Honour the Agent filter on agent run triggers ([535a87d](https://github.com/umbraco/Umbraco.AI/commit/535a87dc462662b3df9df79ff10115bb509a4c75))

## [18.0.1-rc.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@18.0.1-rc.3...Umbraco.AI.Automate@18.0.1-rc.4) (2026-09-16)

## [18.0.1-rc.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@18.0.1-rc.2...Umbraco.AI.Automate@18.0.1-rc.3) (2026-09-08)

## [18.0.1-rc.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@18.0.1-rc.1...Umbraco.AI.Automate@18.0.1-rc.2) (2026-08-21)

## [18.0.1-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@18.0.0...Umbraco.AI.Automate@18.0.1-rc.1) (2026-08-19)

### fix

* **automate:** Show what a run_automation call will do on its approval card ([09e12b2](https://github.com/umbraco/Umbraco.AI/commit/09e12b22e27759aa52dddd66316689d59c1d97de))

## [18.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@18.0.0-beta.1...Umbraco.AI.Automate@18.0.0) (2026-07-08)

### Internal

* Graduate to a stable release now that Umbraco.Automate v18 has shipped 18.0.0; bump the Umbraco.Automate.Core dependency floor from 18.0.0-beta to the stable 18.0.0.

## [18.0.0-beta.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@17.0.0-beta.2...Umbraco.AI.Automate@18.0.0-beta.1) (2026-06-25)

### Internal

* Bump major version to align with Umbraco CMS v18.

## [17.0.0-beta.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Automate@17.0.0-beta...Umbraco.AI.Automate@17.0.0-beta.2) (2026-06-22)

### Internal

* Bump major version to align with Umbraco CMS v17.

## [17.0.0-beta](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Automate@17.0.0-beta) (2026-06-10)

Initial beta release of Umbraco.AI.Automate — Umbraco Automate integration for Umbraco.AI agents, exposing AI agents as workflow actions and AI events as workflow triggers.

### feat

* **automate:** Add Umbraco.AI.Automate package (#124) ([2709a3d](https://github.com/umbraco/Umbraco.AI/commit/2709a3dd64a05bf627a0845796490f34be4c8e4b)), closes [#124](https://github.com/umbraco/Umbraco.AI/issues/124)
* **automate:** Add Automate tools for AI agents ([44b4765](https://github.com/umbraco/Umbraco.AI/commit/44b47650d89a2da09ee5c3b3393396056d2eec8d))
* **agent, automate:** Add agent run completed/failed triggers ([88194e7](https://github.com/umbraco/Umbraco.AI/commit/88194e70e2ffcbd2bd5605d66215f59909cf71eb))
* **automate:** Annotate AI step types with section + node permissions ([3378338](https://github.com/umbraco/Umbraco.AI/commit/3378338c818699ca6d919b14fe36ad636498f48f)), closes [#49](https://github.com/umbraco/Umbraco.AI/issues/49)
* **automate:** Always expose raw agent response as a bindable property ([e94a730](https://github.com/umbraco/Umbraco.AI/commit/e94a730fb25ff6d9b97b23b31c6287a51bd78efb))
* **automate:** Give Transcribe Audio action an explicit output type ([df9ec53](https://github.com/umbraco/Umbraco.AI/commit/df9ec537f05cb6e96dca65d98047ef0e22b2608e))
