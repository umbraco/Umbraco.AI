# Changelog - Umbraco.AI.Agent.Copilot

All notable changes to Umbraco.AI.Agent.Copilot will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.2.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.2.4...Umbraco.AI.Agent.Copilot@17.2.5) (2026-12-21)

### Internal

* Updated to align with Umbraco.AI 17.11.0

## [17.2.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.2.3...Umbraco.AI.Agent.Copilot@17.2.4) (2026-12-14)

### Internal

* Bump to align with Umbraco.AI 17.10.0

## [17.2.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.2.2...Umbraco.AI.Agent.Copilot@17.2.3) (2026-12-02)

### fix

* **core,copilot:** Refuse AI writes to a language a page doesn't have (#828) ([655a8e6](https://github.com/umbraco/Umbraco.AI/commit/655a8e6cd28070ce11d32b8439506aab8af3790b)), closes [#828](https://github.com/umbraco/Umbraco.AI/issues/828) [#827](https://github.com/umbraco/Umbraco.AI/issues/827) [#804](https://github.com/umbraco/Umbraco.AI/issues/804)

## [17.2.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.2.1...Umbraco.AI.Agent.Copilot@17.2.2) (2026-11-17)

### fix

* **agent-ui,copilot,copilot-workspace:** Send attached files with a clicked starter prompt ([6fd3ebe](https://github.com/umbraco/Umbraco.AI/commit/6fd3ebedb78a23e026e4ed9cd77e591c5c8d6076)), closes [#769](https://github.com/umbraco/Umbraco.AI/issues/769) [#749](https://github.com/umbraco/Umbraco.AI/issues/749)

## [17.2.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.2.0...Umbraco.AI.Agent.Copilot@17.2.1) (2026-11-11)

### fix

* **agent-ui,copilot:** Refresh request context before each follow-up run ([d9df455](https://github.com/umbraco/Umbraco.AI/commit/d9df45528290336584caf4d0298a47d87e821699)), closes [#688](https://github.com/umbraco/Umbraco.AI/issues/688)

## [17.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.1.1...Umbraco.AI.Agent.Copilot@17.2.0) (2026-10-19)

### feat

* **agent-ui,copilot,copilot-workspace:** Aggregate starter prompts across agents in Auto mode ([3fc1518](https://github.com/umbraco/Umbraco.AI/commit/3fc151852b3a015d402ddf3b09f1f3efb4546de0))
* **agent-ui,copilot,copilot-workspace:** Render starter prompts in the empty chat state ([9a6723a](https://github.com/umbraco/Umbraco.AI/commit/9a6723a4971e60e9cd0656a31276eaab8c7ddc98))

## [17.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.1.0...Umbraco.AI.Agent.Copilot@17.1.1) (2026-10-05)

### fix

* **copilot:** Default property value tools to the language being viewed ([2bda49b](https://github.com/umbraco/Umbraco.AI/commit/2bda49b418794350199d81bdd93851f84a21a6b8))
* **core,copilot:** Respect culture variance for values inside blocks ([a107b6c](https://github.com/umbraco/Umbraco.AI/commit/a107b6c2f7bac6ee110fbb3cd8c5fe3b0f2de8ef)), closes [#450](https://github.com/umbraco/Umbraco.AI/issues/450)

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.1.0-rc.4...Umbraco.AI.Agent.Copilot@17.1.0) (2026-10-01)

### fix

* **agent-ui,copilot:** Stop the sidebar Copilot recursing when it first binds to an item ([37ea987](https://github.com/umbraco/Umbraco.AI/commit/37ea987720f3c611b6d5f71be269989181a8c57d)), closes [#383](https://github.com/umbraco/Umbraco.AI/issues/383)
* **core,agent,copilot:** Add missing tool and surface translations ([c8e4de1](https://github.com/umbraco/Umbraco.AI/commit/c8e4de1b9abf4a1277f488f263798155349a5446)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)

## [17.1.0-rc.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.1.0-rc.3...Umbraco.AI.Agent.Copilot@17.1.0-rc.4) (2026-09-16)

### fix

* **agent,copilot:** Stop a restored/aborted thread ever holding a dangling tool_use ([a0c5ee6](https://github.com/umbraco/Umbraco.AI/commit/a0c5ee67878c9b7e5f8ba5009e7eb6c0f840de43)), closes [#381](https://github.com/umbraco/Umbraco.AI/issues/381)

## [17.1.0-rc.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.1.0-rc.2...Umbraco.AI.Agent.Copilot@17.1.0-rc.3) (2026-09-08)

## [17.1.0-rc.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.1.0-rc.1...Umbraco.AI.Agent.Copilot@17.1.0-rc.2) (2026-08-21)

## [17.1.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.0.3...Umbraco.AI.Agent.Copilot@17.1.0-rc.1) (2026-08-12)

### feat

* **agent,copilot:** Lock destructive backend tools out of the contextual copilot surface ([6e4854b](https://github.com/umbraco/Umbraco.AI/commit/6e4854b5484768bddb9f88b8dd8eab0d1dd3fdfc))
* **copilot,agent-ui:** Greet with the item name in the empty chat via an empty-state slot ([c8d8b36](https://github.com/umbraco/Umbraco.AI/commit/c8d8b36bbd8e10b3371383858271929bd56ec592))
* **copilot,agent-ui:** Refocus the contextual copilot with context framing and per-node history ([1de34e4](https://github.com/umbraco/Umbraco.AI/commit/1de34e4a2e1746d5adb2adafa9e1eeafc4c442b7))
* **copilot:** Add contextual floating chat button in supported workspaces ([6cc5d12](https://github.com/umbraco/Umbraco.AI/commit/6cc5d125cc582e6817c907e730cfca68856fb0d6))
* **copilot:** Make the contextual trigger keyboard and screen-reader accessible ([010872c](https://github.com/umbraco/Umbraco.AI/commit/010872ced4f5a788c163192981a192ec13519447))
* **copilot:** Remember the selected agent across reloads ([a389a47](https://github.com/umbraco/Umbraco.AI/commit/a389a47f498e0f331513c0ded20e59d694b27e9a))
* **copilot:** Use the AI sparkles glyph on the contextual copilot button ([4d0fd00](https://github.com/umbraco/Umbraco.AI/commit/4d0fd00a6d0cacc04d6217b5036ca497f2313782))

## [17.0.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.0.4...Umbraco.AI.Agent.Copilot@17.0.5) (2026-09-24)

### fix

* **core,agent,copilot:** Add missing tool and surface translations ([c8e4de1](https://github.com/umbraco/Umbraco.AI/commit/c8e4de1b9abf4a1277f488f263798155349a5446)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)

## [17.0.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.0.3...Umbraco.AI.Agent.Copilot@17.0.4) (2026-08-17)

### fix

* **core,agent,prompt,copilot:** Stop leaking internal components into the shared entry file (#326) ([41f3d61](https://github.com/umbraco/Umbraco.AI/commit/41f3d61d6915bbfcaa461b8cd57e7030fc0a4f0a)), closes [#326](https://github.com/umbraco/Umbraco.AI/issues/326) [#324](https://github.com/umbraco/Umbraco.AI/issues/324)

## [17.0.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.0.1...Umbraco.AI.Agent.Copilot@17.0.3) (2026-08-11)

### fix

* **core,copilot:** Persist contextual copilot history by keying on the reactive entity unique ([4b5c1fa](https://github.com/umbraco/Umbraco.AI/commit/4b5c1faf1439606f0ed8901ee69536570d73d61d))

### refactor

* **agent-ui,copilot:** Rename the empty-state slot to empty-state-message ([5a43dd4](https://github.com/umbraco/Umbraco.AI/commit/5a43dd47ce5f4ebbd324f75238b3bdf06ad618d5))
* **copilot:** Centralise FAB ownership and derive support from adapters ([3eb4668](https://github.com/umbraco/Umbraco.AI/commit/3eb46687bfcb96316db5970ac26264b66e9cc2e9))
* **copilot:** Extract the hide-debounce and ref-count the section observable ([8831d08](https://github.com/umbraco/Umbraco.AI/commit/8831d08561df6f329e2dc4659708893e0fcd69a0))
* **copilot:** Remove retired header-app section stack and unify trigger visibility ([b3c1254](https://github.com/umbraco/Umbraco.AI/commit/b3c1254c89022e758b2a1463f3a0e2237b7dcab6))

## [17.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@17.0.0...Umbraco.AI.Agent.Copilot@17.0.1) (2026-07-27)

### fix

* **copilot:** stage invariant/shared properties with null culture (v17) (#248) ([3f0fd0c](https://github.com/umbraco/Umbraco.AI/commit/3f0fd0c47ec4f408497c495f891dab4ec067d5ca)), closes [#248](https://github.com/umbraco/Umbraco.AI/issues/248)

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@1.0.1...Umbraco.AI.Agent.Copilot@17.0.0) (2026-06-22)

### Internal

* Bump major version to align with Umbraco CMS v17.

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@1.0.0...Umbraco.AI.Agent.Copilot@1.0.1) (2026-06-04)

### Internal

* Bump to align with Umbraco.AI 1.14.0.

## [1.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@1.0.0-alpha7...Umbraco.AI.Agent.Copilot@1.0.0) (2026-05-14)

### feat

* **copilot:** Add property value operation tools ([310194b](https://github.com/umbraco/Umbraco.AI/commit/310194be876ca9658638cd7814a22ed07db75ac7))
* **copilot:** Add save and save_and_publish frontend tools ([2226c70](https://github.com/umbraco/Umbraco.AI/commit/2226c70a95d14a1b1940d0d12b28848026fac99f))
* **copilot:** Provide entity adapter context to copilot tools ([ece257f](https://github.com/umbraco/Umbraco.AI/commit/ece257f1ca2e2bcf9f5ec6f18327f4bd3700940e))
* **core,copilot,deps:** Add schema-aware property tooling for agents ([418847a](https://github.com/umbraco/Umbraco.AI/commit/418847a118dbd15a290906f4cc6dd95d7a95a61a))

### fix

* **copilot:** Hide Auto agent option when only one agent is available ([e4bad2a](https://github.com/umbraco/Umbraco.AI/commit/e4bad2a574c13594aa06dd985d1203f7567274be))
* **copilot:** Spell out replace semantics + read-merge requirement on set_value ([26afa7c](https://github.com/umbraco/Umbraco.AI/commit/26afa7c2d8511938cf3ca38f6b4d2e8e52e251f2))
* **copilot:** Tighten set_value description so Sonnet 4.6 invokes instead of narrating ([10eca8c](https://github.com/umbraco/Umbraco.AI/commit/10eca8c1235e0382b95fcebe6f752d81a7fae8a4))

### Notes

First stable 1.0.0 release.

## [1.0.0-alpha7](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@1.0.0-alpha6...Umbraco.AI.Agent.Copilot@1.0.0-alpha7) (2026-04-30)

### fix

* **copilot:** Bump Umbraco CMS peer dependency minimum to 17.3.0 ([342d3e1](https://github.com/umbraco/Umbraco.AI/commit/342d3e1ff10bf9e22be17b5c441a030e0327d4ab))
* **ui,copilot:** Add missing localization keys for semantic search and set value tools ([b7a527d](https://github.com/umbraco/Umbraco.AI/commit/b7a527defa243059802b4b6e309081a6e29b1a28))

## [1.0.0-alpha6](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@1.0.0-alpha5...Umbraco.AI.Agent.Copilot@1.0.0-alpha6) (2026-04-08)

### fix

* **copilot:** Keep sidebar content visible during close transition ([01c60c8](https://github.com/umbraco/Umbraco.AI/commit/01c60c8a6c1eb130cbebfd97a2511109e0480b42))
* **speechtotext,copilot:** Stop recording when copilot drawer closes ([194f01d](https://github.com/umbraco/Umbraco.AI/commit/194f01d4d493b07463f9a7becc880273b05be9d4))

## [1.0.0-alpha5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@1.0.0-alpha4...Umbraco.AI.Agent.Copilot@1.0.0-alpha5) (2026-03-16)

### fix

* **core,prompt,agent,copilot:** Add white-space nowrap to all uui-tag elements ([e4e9c04](https://github.com/umbraco/Umbraco.AI/commit/e4e9c04e3cbe7eb1c8782c20915032081d421f55))

## [1.0.0-alpha4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@1.0.0-alpha3...Umbraco.AI.Agent.Copilot@1.0.0-alpha4) (2026-03-04)

## [1.0.0-alpha3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@1.0.0-alpha2...Umbraco.AI.Agent.Copilot@1.0.0-alpha3) (2026-02-17)

### feat

* **agent,copilot:** Add surface context contributor and frontend integration ([017aca1](https://github.com/umbraco/Umbraco.AI/commit/017aca1cb889a068035a771cd765360e03ed33e3))
* **copilot:** Add auto mode with synthetic Auto agent ([3a681df](https://github.com/umbraco/Umbraco.AI/commit/3a681df936544367ae79ab589eb9c2287f100d23))
* **copilot:** Add dynamic section compatibility system ([58b8af9](https://github.com/umbraco/Umbraco.AI/commit/58b8af9897f1ce5e35d3968bb74ec773de4a2387))
* **copilot:** Always show Auto option in agent dropdown ([32c3a9a](https://github.com/umbraco/Umbraco.AI/commit/32c3a9a2be23b456dadfdd8228d2505ce2b1667d))
* **copilot:** Improve context-aware filtering with reactive observables ([a6305fe](https://github.com/umbraco/Umbraco.AI/commit/a6305fe18c0139b2912f5f33fa1ec2babe1645be))
* **copilot:** Send section context to backend for tool filtering ([1a90ac0](https://github.com/umbraco/Umbraco.AI/commit/1a90ac08312590a26143c2a9b332b72764cbbf03))
* **core,copilot:** Add manifest-driven request context contributor system ([ec3f985](https://github.com/umbraco/Umbraco.AI/commit/ec3f98503ed98b96e86f3a6c78f9320922eccb3b))

### fix

* **copilot:** Add missing section-compatibility.ts file ([d96d84c](https://github.com/umbraco/Umbraco.AI/commit/d96d84c38af4d5a3ea8f79802692166aca9d666a))
* **copilot:** Ensure agent list renders immediately on page load ([185b9cd](https://github.com/umbraco/Umbraco.AI/commit/185b9cd5a2e33eb936f109f26e1199906d9046e1))
* **copilot:** Fix section-detector import paths ([c39633c](https://github.com/umbraco/Umbraco.AI/commit/c39633cea8709ec14764c7423f7fd89ac91fc57b))
* **copilot:** Prevent history API corruption with multiple section observers ([5450850](https://github.com/umbraco/Umbraco.AI/commit/545085058ad474dbf0b6712f3bc2121ff6221c15))
* **core,agent,prompt,copilot:** Add client ready promises to prevent race conditions ([8b961db](https://github.com/umbraco/Umbraco.AI/commit/8b961dbf5c0c8e74198772c6ff44e570238e7c1d))
* **tools:** Filter non-numeric issue references from changelogs ([5e70577](https://github.com/umbraco/Umbraco.AI/commit/5e70577235083b4b488c0512ba1736aaf83f7775)), closes [#36](https://github.com/umbraco/Umbraco.AI/issues/36) [#33](https://github.com/umbraco/Umbraco.AI/issues/33)

### refactor

* **agent,copilot:** Rename context dimensions to scope dimensions ([a888be0](https://github.com/umbraco/Umbraco.AI/commit/a888be09565460ad1b41f3ace9fce3f696e9c948))
* **copilot:** Consolidate section compatibility types into base types.ts ([b9d9067](https://github.com/umbraco/Umbraco.AI/commit/b9d906753b26bccd6859b251d97f8aa74ea66521))
* **copilot:** Rename section-detector to context-observer ([edd7eec](https://github.com/umbraco/Umbraco.AI/commit/edd7eecfc2a310ed3ddd50f1a56f7b0051ba30ad))
* **core,agent-ui,copilot:** Extract surface contributor into reusable kind ([7e2100c](https://github.com/umbraco/Umbraco.AI/commit/7e2100c5c3a69f81b71988378fc6997f4beaa5c5))
* **core,agent-ui,copilot:** Rename surface kind to agentSurface ([c578ef3](https://github.com/umbraco/Umbraco.AI/commit/c578ef3aa9a88f925241b2ea811dc83563d19a5c))
* **core,agent,copilot:** Rename SectionAlias to Section ([353e167](https://github.com/umbraco/Umbraco.AI/commit/353e1670fdcdc09f88c9055d81d7b688b693bccc))

## [1.0.0-alpha2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI.Agent.Copilot@1.0.0-alpha1...Umbraco.AI.Agent.Copilot@1.0.0-alpha2) (2026-02-10)

### feat

* **agent-ui,copilot:** Extract shared chat UI into @umbraco-ai/agent-ui package ([71ecf0c](https://github.com/umbraco/Umbraco.AI/commit/71ecf0cf411c2698534332b728bd8be87029fb42))
* **agent-ui,copilot:** Implement entity context contract and move frontend tool repository ([27a29ba](https://github.com/umbraco/Umbraco.AI/commit/27a29ba089bb79bfa12b6102bcae297c624d439f))
* **copilot:** Add localization keys for frontend tools ([5d2beca](https://github.com/umbraco/Umbraco.AI/commit/5d2becaf7ffe9a097dc03fe3a9819601175f5973))
* **copilot:** Add scope property to tool manifests and update repository ([7994a52](https://github.com/umbraco/Umbraco.AI/commit/7994a52b75e5e19587f9df286575fa333feaa01d))
* **copilot:** Disable chat input when no agents available ([267df0b](https://github.com/umbraco/Umbraco.AI/commit/267df0b6187e8d11635af6b0cf171cdb5fef496b))
* **copilot:** Filter agent repository observable using RxJS operators ([093fc52](https://github.com/umbraco/Umbraco.AI/commit/093fc529dd073b662d78df0c8a58e70ac4ab0b90))
* **copilot:** Subscribe to copilot agent observable in context ([5843cf7](https://github.com/umbraco/Umbraco.AI/commit/5843cf7cc4528c106735d0106cef0aef3398880a))
* **core,agent,copilot:** Add tool metadata flow for scope and destructive permissions ([6e9efbc](https://github.com/umbraco/Umbraco.AI/commit/6e9efbc5cd01b4fb79ec3731a47e4ca64b05efb7))
* **tools:** Add tool permission override components ([c355ded](https://github.com/umbraco/Umbraco.AI/commit/c355dedaa9adcf107c219d0ea25ff0f47898397e))
* **tools:** Add tool scope infrastructure for permission management ([766a28e](https://github.com/umbraco/Umbraco.AI/commit/766a28e4529ba0b7f4c49bc2ce9f32e02600b84b))
* **tools:** Add tool scope picker component ([4ce9270](https://github.com/umbraco/Umbraco.AI/commit/4ce9270f181d83c83b94004d69dbb64fcf109802))

### fix

* **copilot:** Copilot should have dependency on Umbraco.AI.Agent ([a0f1724](https://github.com/umbraco/Umbraco.AI/commit/a0f1724f704dab4d37acb11431f74e840babe27e)), closes [#36](https://github.com/umbraco/Umbraco.AI/issues/36)
* **copilot:** Fix merge conflict resolution issues ([fc76ff9](https://github.com/umbraco/Umbraco.AI/commit/fc76ff94c8660a5d6b6b69b07a478b42e672ee0d))
* **copilot:** Fixed copilot package being too liberal with the umbraco-marketplace tag ([ff7bbf6](https://github.com/umbraco/Umbraco.AI/commit/ff7bbf6bfd46b2d02d50f32cee2c6ae89caa821c))
* **copilot:** Hide agent dropdown when no agents available ([56e927e](https://github.com/umbraco/Umbraco.AI/commit/56e927e9f541ccaabfaa9428cffcf9050f27a1cd))
* **copilot:** Remove duplicate import map entries ([3d53c5d](https://github.com/umbraco/Umbraco.AI/commit/3d53c5da6a5c97d299de374cca097fc1f59aa012))
* **copilot:** Update version to 1.0.0-alpha2 following semver pre-release conventions ([4229407](https://github.com/umbraco/Umbraco.AI/commit/42294075c238c273ff94837482171c12c153f4b5))
* **core,tools:** Fix TypeScript compilation errors ([feae61a](https://github.com/umbraco/Umbraco.AI/commit/feae61a279c8181e189c4206a29375309078cb7c))
* **tools:** Update tool scope override to use item picker modal ([5ca2eaa](https://github.com/umbraco/Umbraco.AI/commit/5ca2eaad8c92bbcd4809b2c5b911e98a6973715e))
## [1.0.0-alpha1] - 2026-02-03

Initial release.

[1.0.0-alpha1]: https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.Agent.Copilot@1.0.0-alpha1
