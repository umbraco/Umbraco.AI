# Changelog - Umbraco.AI

All notable changes to Umbraco.AI will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [17.11.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.10.0...Umbraco.AI@17.11.0) (2026-12-21)

### feat

* **core,agent,automate,openai,typesafe:** Move Decision onto M.E.AI's IDecisionClient (#890) ([a0f4a2a](https://github.com/umbraco/Umbraco.AI/commit/a0f4a2a066b334b687f537cd19c01c2a5557969c)), closes [#890](https://github.com/umbraco/Umbraco.AI/issues/890) [#884](https://github.com/umbraco/Umbraco.AI/issues/884)
* **core:** Media resources read the file's text (#885) ([16abc27](https://github.com/umbraco/Umbraco.AI/commit/16abc27302815c86c80e47b44e1216f5326343d7)), closes [#885](https://github.com/umbraco/Umbraco.AI/issues/885) [#883](https://github.com/umbraco/Umbraco.AI/issues/883)
* **core:** Add personal context (picked AI Contexts and own resources) with site and per-user switches (#850) ([8597ea0](https://github.com/umbraco/Umbraco.AI/commit/8597ea0ddfa5b1b60d0390eb5919ff77a61238fe)), closes [#850](https://github.com/umbraco/Umbraco.AI/issues/850)

### fix

* **core,search,agent,prompt,conversations:** Start SQLite write scopes with a write (#924) ([69b8b0f](https://github.com/umbraco/Umbraco.AI/commit/69b8b0fb610bbb7533f868f18346b6d8477cbc3a)), closes [#924](https://github.com/umbraco/Umbraco.AI/issues/924) [#901](https://github.com/umbraco/Umbraco.AI/issues/901) [#892](https://github.com/umbraco/Umbraco.AI/issues/892) [#892](https://github.com/umbraco/Umbraco.AI/issues/892)
* **core:** Give test graders their own id when saved without one (#896) ([54e6a7c](https://github.com/umbraco/Umbraco.AI/commit/54e6a7c765a69736e05821c549167235ce70e57d)), closes [#896](https://github.com/umbraco/Umbraco.AI/issues/896) [#887](https://github.com/umbraco/Umbraco.AI/issues/887) [#895](https://github.com/umbraco/Umbraco.AI/issues/895)
* **core:** Reject duplicate grader or variation ids when saving a test (#917) ([59b59db](https://github.com/umbraco/Umbraco.AI/commit/59b59dbb201f6a978fde98ab9deab4d2a52f20c2)), closes [#917](https://github.com/umbraco/Umbraco.AI/issues/917) [#907](https://github.com/umbraco/Umbraco.AI/issues/907)
* **core:** Rename the Judge Profile ID label to Judge Profile (#920) ([31f254c](https://github.com/umbraco/Umbraco.AI/commit/31f254c1778a327bca48d2d97999b5d71f67d797)), closes [#920](https://github.com/umbraco/Umbraco.AI/issues/920) [#909](https://github.com/umbraco/Umbraco.AI/issues/909) [#919](https://github.com/umbraco/Umbraco.AI/issues/919)
* **core:** Report a refused version rollback as 400, not 404 (#936) ([29bd6c1](https://github.com/umbraco/Umbraco.AI/commit/29bd6c17564f048a2464df0c4883aa7e6c521be8)), closes [#936](https://github.com/umbraco/Umbraco.AI/issues/936) [#923](https://github.com/umbraco/Umbraco.AI/issues/923)
* **core:** Show a readable summary as the embedding audit response (#932) ([23b02b7](https://github.com/umbraco/Umbraco.AI/commit/23b02b799a67d48a4049132af589027f494e918d)), closes [#932](https://github.com/umbraco/Umbraco.AI/issues/932) [#915](https://github.com/umbraco/Umbraco.AI/issues/915)
* **core:** Show the request and answers in Extraction audit entries (#902) ([bacca2c](https://github.com/umbraco/Umbraco.AI/commit/bacca2c8e798aed4db27b30d6dba492a342743ad)), closes [#902](https://github.com/umbraco/Umbraco.AI/issues/902) [#888](https://github.com/umbraco/Umbraco.AI/issues/888) [#894](https://github.com/umbraco/Umbraco.AI/issues/894)
* **core:** Use PascalCase for every version diff path (#904) ([f4a8248](https://github.com/umbraco/Umbraco.AI/commit/f4a8248ec2889c7f30771106e6a6940bb47cc139)), closes [#904](https://github.com/umbraco/Umbraco.AI/issues/904) [#900](https://github.com/umbraco/Umbraco.AI/issues/900) [#849](https://github.com/umbraco/Umbraco.AI/issues/849)

### Dependencies

* Microsoft.Extensions.AI moves from 10.7 to 11.1.
* PdfPig is a new dependency, used to read the text of PDF files for media resources.

## [17.10.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.9.0...Umbraco.AI@17.10.0) (2026-12-14)

### feat

* **core:** Declare default model so unsupported settings are removed ([f218715](https://github.com/umbraco/Umbraco.AI/commit/f218715b6c01753f58911ced1eb88f44460a9507))

### fix

* **core:** Add a typed name that matches a suggestion when clicking away from a picker, and flag one that matches none, closes [#873](https://github.com/umbraco/Umbraco.AI/issues/873)
* **core,agent,automate:** Cancelled runs and Run Completed response (v17 port) (#860) ([071fe36](https://github.com/umbraco/Umbraco.AI/commit/071fe3694bea4d21d1fe228d6d19ff5439429fbf)), closes [#860](https://github.com/umbraco/Umbraco.AI/issues/860)

## [17.9.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.8.2...Umbraco.AI@17.9.0) (2026-12-02)

### feat

* **core,agent,prompt,automate,agent-deploy,prompt-deploy,copilot-workspace:** Granular permissions (#804) ([1eefe3d](https://github.com/umbraco/Umbraco.AI/commit/1eefe3dcbf2ab4a63a9fbab97b1437ba0107cb09)), closes [#804](https://github.com/umbraco/Umbraco.AI/issues/804) [#779](https://github.com/umbraco/Umbraco.AI/issues/779)
* **core,search:** Let the AI find unpublished pages (#838) ([263da43](https://github.com/umbraco/Umbraco.AI/commit/263da43fa485fccecf67745e5335f08be84d739c)), closes [#838](https://github.com/umbraco/Umbraco.AI/issues/838) [#832](https://github.com/umbraco/Umbraco.AI/issues/832) [#833](https://github.com/umbraco/Umbraco.AI/issues/833) [#821](https://github.com/umbraco/Umbraco.AI/issues/821)

### fix

* **core,copilot:** Refuse AI writes to a language a page doesn't have (#828) ([655a8e6](https://github.com/umbraco/Umbraco.AI/commit/655a8e6cd28070ce11d32b8439506aab8af3790b)), closes [#828](https://github.com/umbraco/Umbraco.AI/issues/828) [#827](https://github.com/umbraco/Umbraco.AI/issues/827) [#804](https://github.com/umbraco/Umbraco.AI/issues/804)
* **core,search:** Read culture-variant content in the requested culture (#822) ([ba32eba](https://github.com/umbraco/Umbraco.AI/commit/ba32eba4bdaf882f1b8e09d35d5e49d88ba9993f)), closes [#822](https://github.com/umbraco/Umbraco.AI/issues/822) [#821](https://github.com/umbraco/Umbraco.AI/issues/821)
* **core:** Check language access when publishing all languages (#836) ([de68b8a](https://github.com/umbraco/Umbraco.AI/commit/de68b8ac48805312c8cca3f959e2dd7593479d56)), closes [#836](https://github.com/umbraco/Umbraco.AI/issues/836) [#835](https://github.com/umbraco/Umbraco.AI/issues/835)
* **core:** Refuse AI writes to shared fields a user can't edit (#840) ([634d176](https://github.com/umbraco/Umbraco.AI/commit/634d176f52286c90c5a8e015afe66d9fe1fae18b)), closes [#840](https://github.com/umbraco/Umbraco.AI/issues/840) [#834](https://github.com/umbraco/Umbraco.AI/issues/834)
* **core:** Return every picked context when the AI Context Picker allows multiple (#816) ([f190810](https://github.com/umbraco/Umbraco.AI/commit/f190810759bab2c8db4fc8cf20ae22fc1ecaa368)), closes [#816](https://github.com/umbraco/Umbraco.AI/issues/816) [#815](https://github.com/umbraco/Umbraco.AI/issues/815) [#802](https://github.com/umbraco/Umbraco.AI/issues/802)

## [17.8.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.8.1...Umbraco.AI@17.8.2) (2026-11-23)

### fix

* **core:** Check every address the web fetch tool connects to (#793) ([c45917c](https://github.com/umbraco/Umbraco.AI/commit/c45917c611fcbb0ce7b3f7e3130f127c4d509a07)), closes [#793](https://github.com/umbraco/Umbraco.AI/issues/793) [#783](https://github.com/umbraco/Umbraco.AI/issues/783)
* **core:** Don't fail get-content on pages with member pickers (#790) ([b875673](https://github.com/umbraco/Umbraco.AI/commit/b87567318d9f88f86879579f66599fc8ac86df74)), closes [#790](https://github.com/umbraco/Umbraco.AI/issues/790)
* **core:** Require ImageSharp 3.2.0 or later to pick up its security fixes (#796) ([2472583](https://github.com/umbraco/Umbraco.AI/commit/2472583e036de3ce95a2e8913200349cf2ce5045)), closes [#796](https://github.com/umbraco/Umbraco.AI/issues/796)

### perf

* **core:** Load picked AI contexts in one query (#798) ([73448ae](https://github.com/umbraco/Umbraco.AI/commit/73448ae4f12d279cfae6bfc9319f37a45288bb91)), closes [#798](https://github.com/umbraco/Umbraco.AI/issues/798)

## [17.8.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.8.0...Umbraco.AI@17.8.1) (2026-11-17)

### fix

* **core,prompt,agent,conversations,search:** Run database migrations before other packages start ([56914bc](https://github.com/umbraco/Umbraco.AI/commit/56914bc9e93965d450b1046d1b283512ec54cd6d)), closes [#685](https://github.com/umbraco/Umbraco.AI/issues/685)
* **core:** Check property values in content and media create/update tools ([15b1b57](https://github.com/umbraco/Umbraco.AI/commit/15b1b5735fd92b70c24565051ee7d74b0971ae1d)), closes [#768](https://github.com/umbraco/Umbraco.AI/issues/768) [#767](https://github.com/umbraco/Umbraco.AI/issues/767)
* **core:** Reject Multi URL Picker links without a target in set_value ([b885819](https://github.com/umbraco/Umbraco.AI/commit/b885819e26bc3845f24afb03bcba76224c8dd4c5)), closes [#763](https://github.com/umbraco/Umbraco.AI/issues/763) [#764](https://github.com/umbraco/Umbraco.AI/issues/764) [#746](https://github.com/umbraco/Umbraco.AI/issues/746)
* **core:** Save AI-added Multi URL Picker links with their target ([0ac8e07](https://github.com/umbraco/Umbraco.AI/commit/0ac8e072a9e6dd7e092380efb1e11531f4f7065b)), closes [#746](https://github.com/umbraco/Umbraco.AI/issues/746)
* **core:** Save block settings with the configured settings element type ([5997a27](https://github.com/umbraco/Umbraco.AI/commit/5997a2797e591178f412cfefbf76aa0a77c6e808)), closes [#774](https://github.com/umbraco/Umbraco.AI/issues/774) [#747](https://github.com/umbraco/Umbraco.AI/issues/747)
* **core:** Stop unrecognised property values failing content tools with an object cycle ([35dd734](https://github.com/umbraco/Umbraco.AI/commit/35dd73431fc0561e41c1f3ad64a37ef1ffa335c7)), closes [#754](https://github.com/umbraco/Umbraco.AI/issues/754) [#760](https://github.com/umbraco/Umbraco.AI/issues/760)
* **core:** Tell agents the search tool only finds published content ([a3414b8](https://github.com/umbraco/Umbraco.AI/commit/a3414b86bf92f99ddeaf3eb0fad451a61a2dd1e7))

## [17.8.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.7.0...Umbraco.AI@17.8.0) (2026-11-11)

### feat

* **core:** Add AIClientRetryPolicy that doesn't retry an out-of-credit reply ([549d898](https://github.com/umbraco/Umbraco.AI/commit/549d898d542e4cd18fb11250a3560fe6dd260c73)), closes [#709](https://github.com/umbraco/Umbraco.AI/issues/709)

### fix

* **agent,agent-ui,core:** Remove a guardrail-blocked answer and keep it out of history ([aac801c](https://github.com/umbraco/Umbraco.AI/commit/aac801cb6c93425dee2c738a55f28d5fba3cc65e)), closes [#712](https://github.com/umbraco/Umbraco.AI/issues/712) [#717](https://github.com/umbraco/Umbraco.AI/issues/717)
* **core,automate:** Recognise OpenAI's credit_balance_exhausted reply as out of credit ([b7dbc0d](https://github.com/umbraco/Umbraco.AI/commit/b7dbc0db815040cbfe71b6ba1db5c3cd4f70c8e2)), closes [#702](https://github.com/umbraco/Umbraco.AI/issues/702) [#709](https://github.com/umbraco/Umbraco.AI/issues/709)
* **core:** Read Markdown editor properties as text in get_umbraco_content ([b168c4e](https://github.com/umbraco/Umbraco.AI/commit/b168c4e3ead5e8cbded7ebe12f8370a55188f78d))
* **core:** Read rich text properties as text in get_umbraco_content ([737f1c9](https://github.com/umbraco/Umbraco.AI/commit/737f1c9df42ec0b70a22a1be57a02f9b18931f8c))
* **core:** Say the account is out of credit instead of "rate limit reached" ([1b8fa92](https://github.com/umbraco/Umbraco.AI/commit/1b8fa928195f8e4387d6643182d2ab6cae8e2c0c)), closes [#702](https://github.com/umbraco/Umbraco.AI/issues/702)

## [17.7.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.6.1...Umbraco.AI@17.7.0) (2026-11-03)

### feat

* **core:** Add an experimental Extraction capability that pulls typed values (text, number, date, time, date-time, duration and lists) out of text, enabled with the `Umbraco:AI:Experimental:Extraction` feature flag. Includes `IAIExtractionService`, an `extraction/extract` Management API endpoint, `UaiExtractionController` in `@umbraco-ai/core`, Extraction profiles, a default Extraction profile setting and an Extraction field list property editor. Off by default ([d9791fe](https://github.com/umbraco/Umbraco.AI/commit/d9791fe90cfc8b087bcc32f0909b323c87cfde4f))
* **core:** Make audit log tool argument and result limits configurable ([b7f5d4a](https://github.com/umbraco/Umbraco.AI/commit/b7f5d4a1641a3814d767f992a26baa9e895a658a))

### fix

* **api:** Keep option keys as sent in Decision choice probabilities ([0c62d41](https://github.com/umbraco/Umbraco.AI/commit/0c62d417637a04963d53379c0b1908f854fae92c))
* **core:** Check the experimental flag inside the Decision and Image Generation services ([20378a3](https://github.com/umbraco/Umbraco.AI/commit/20378a3bc8bcc08dbf36ddf9f67fe652e893a5b2)), closes [#660](https://github.com/umbraco/Umbraco.AI/issues/660)
* **core:** Keep the document template when AI content tools save ([93006d8](https://github.com/umbraco/Umbraco.AI/commit/93006d88dad86cf99938ffce54991c25ecb14158)), closes [#645](https://github.com/umbraco/Umbraco.AI/issues/645)
* **core:** Leave new content's template to the CMS default ([968fa38](https://github.com/umbraco/Umbraco.AI/commit/968fa38dbe3ba84e2359bfad8af152bb7529da96))
* **core:** Redact audit log tool content before escaping and truncation ([8dc0620](https://github.com/umbraco/Umbraco.AI/commit/8dc0620bc620b1c3a600e571fae19ae89b5e130a))
* **core:** Stop AI content and media write tools losing data they didn't touch ([a0c6283](https://github.com/umbraco/Umbraco.AI/commit/a0c628368118e4ca9c88d05b92a57a7b1fb268a9)), closes [#666](https://github.com/umbraco/Umbraco.AI/issues/666)
* **imagegeneration:** Mark image builder guardrail methods obsolete ([414287d](https://github.com/umbraco/Umbraco.AI/commit/414287d06a9b7065e07c8d3780cef1d0d8dfb57d))

## [17.6.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.6.0...Umbraco.AI@17.6.1) (2026-10-26)

### fix

* **core:** Check section access before content and media tool operations ([26779fe](https://github.com/umbraco/Umbraco.AI/commit/26779feebb8b45e79e8745b97903c5ae6dcff84f))
* **core:** Limit content and media read tools to what the acting user can access ([1855d38](https://github.com/umbraco/Umbraco.AI/commit/1855d3819e90bf270982a7e0c44173a7f724ea8a))
* **core:** Limit search_umbraco to what the acting user can access ([8921731](https://github.com/umbraco/Umbraco.AI/commit/89217316e1f24a602416e41322d1d1557050cf77))

## [17.6.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.5.2...Umbraco.AI@17.6.0) (2026-10-19)

### feat

* **core,automate:** Add a key/value list editor for Ask pick-one options ([379b9d2](https://github.com/umbraco/Umbraco.AI/commit/379b9d2b9e6715c5f308c2336e27326d81dd004e))
* **core,prompt,agent:** Let packages create items with a known Id ([74501bf](https://github.com/umbraco/Umbraco.AI/commit/74501bfd12e954960fd9398a758ea2f48603e647)), closes [#545](https://github.com/umbraco/Umbraco.AI/issues/545) [#544](https://github.com/umbraco/Umbraco.AI/issues/544)
* **core,prompt:** Give test graders run usage and a per-model, per-feature breakdown ([e92576f](https://github.com/umbraco/Umbraco.AI/commit/e92576fadb7e47a17c3bfd73c86dfd72c6b8043b)), closes [#516](https://github.com/umbraco/Umbraco.AI/issues/516)
* **core,typesafe,deploy,automate,agent:** Add the experimental Decision capability: ask an AI model yes/no, pick-one or score questions and get typed answers back. Includes a Decision question list property editor, a Decision Judge test grader and a Decision Safety Judge guardrail evaluator. Off by default; enable it with `Umbraco:AI:Experimental:Decision` ([6c338c2](https://github.com/umbraco/Umbraco.AI/commit/6c338c247273031ba7677db632729d2789fc0157)), closes [#419](https://github.com/umbraco/Umbraco.AI/issues/419)
* **core:** Add AIRequiresCapability marker for evaluators and graders ([2f4c7b0](https://github.com/umbraco/Umbraco.AI/commit/2f4c7b06f961138d18936bed5e1fb4d304965235))
* **core:** Hide capability-bound evaluators and graders from listings ([7f3d3eb](https://github.com/umbraco/Umbraco.AI/commit/7f3d3ebbe8db4315c94dbe5d079caaee987642e2))
* **core:** Let packages create tests, runs and log entries with a known Id ([b411b31](https://github.com/umbraco/Umbraco.AI/commit/b411b315a9eb920152056ad17218278f258c4703))
* **core:** Show test run token usage as readable values instead of raw JSON ([3392623](https://github.com/umbraco/Umbraco.AI/commit/33926231bc8b31744936200db0680baf4d388900)), closes [#523](https://github.com/umbraco/Umbraco.AI/issues/523)
* **core:** Show the input next to each grader result ([d7388d4](https://github.com/umbraco/Umbraco.AI/commit/d7388d40d801cd62158ab89c7508b3436232bad4)), closes [#506](https://github.com/umbraco/Umbraco.AI/issues/506)
* **core:** Show the prompt or agent alias in the AI log ([4fa9260](https://github.com/umbraco/Umbraco.AI/commit/4fa92607f7e42061878a5d0bac21257fe50fa163)), closes [#500](https://github.com/umbraco/Umbraco.AI/issues/500)
* **core:** Show the weighted score on the test overview and run list ([f02fc27](https://github.com/umbraco/Umbraco.AI/commit/f02fc27ba4c682b66d1d7d2d1325ca00b1e3b11e)), closes [#507](https://github.com/umbraco/Umbraco.AI/issues/507)
* **core:** Show token usage, AI call time and failed calls in test run comparisons ([7676b36](https://github.com/umbraco/Umbraco.AI/commit/7676b362c9e97d35aa52902a248b0c2a0cc9423c)), closes [#522](https://github.com/umbraco/Umbraco.AI/issues/522)

### fix

* **core,agent,copilot-workspace:** Show the real reason when an AI management request fails ([91aeaa6](https://github.com/umbraco/Umbraco.AI/commit/91aeaa679d3aa7c3c99021b02d87e3d29f44b3b2))
* **core,agent,prompt:** Count agent and prompt runs, not every AI call in them ([56d45ca](https://github.com/umbraco/Umbraco.AI/commit/56d45ca360aaa569e4c4ff86621c5a7e6aa9635e)), closes [#564](https://github.com/umbraco/Umbraco.AI/issues/564)
* **core,agent:** Keep each AI call's runtime context to its own async flow ([317c487](https://github.com/umbraco/Umbraco.AI/commit/317c487506f14abfa29666c4d19277e9d8246104))
* **core,deploy:** Validate default profile capabilities when saving settings ([026a17d](https://github.com/umbraco/Umbraco.AI/commit/026a17dcc50d2bb843e373e4bb2c8a47bc57a614))
* **core:** Carry the caller's scope through streams and document per-flow contexts ([435afce](https://github.com/umbraco/Umbraco.AI/commit/435afce536f8def948176b701e30ca53f8b1de61))
* **core:** Clearer context tool message when a call has no on-demand resources ([364ba0d](https://github.com/umbraco/Umbraco.AI/commit/364ba0dad67c6b80a2b6beb5ea6fb86540fcc7d2))
* **core:** Count a nested AI call's time once, not again in its parent ([4c62e11](https://github.com/umbraco/Umbraco.AI/commit/4c62e11c68ffc5ffe86ff758277afc0614b82e4c)), closes [#563](https://github.com/umbraco/Umbraco.AI/issues/563)
* **core:** Fail on an unknown profile alias instead of using the default profile ([e27a675](https://github.com/umbraco/Umbraco.AI/commit/e27a675988bf29298fcff1bb51939cb8e0b704b2))
* **core:** Give each AI capability its own icon ([94aa627](https://github.com/umbraco/Umbraco.AI/commit/94aa627b575ff87cb02805630a93a291f922e0e5))
* **core:** Give nested AI calls their own runtime context ([7031755](https://github.com/umbraco/Umbraco.AI/commit/7031755e85787d321997d0a5454d32e440cdd7a5))
* **core:** Group live and aggregated usage statistics the same way ([2aef44e](https://github.com/umbraco/Umbraco.AI/commit/2aef44ebb638ee30a9d3626ba50ced9ce963077b)), closes [#565](https://github.com/umbraco/Umbraco.AI/issues/565)
* **core:** Keep each AI call's resolved context to its own async flow ([60dbae3](https://github.com/umbraco/Umbraco.AI/commit/60dbae36f455ec045d212463a8b70bcad3593dfe)), closes [#524](https://github.com/umbraco/Umbraco.AI/issues/524)
* **core:** Keep the caller's chat options when applying a runtime override ([88040d1](https://github.com/umbraco/Umbraco.AI/commit/88040d1bafeefd790b1373f49534bc07c2ced4ae))
* **core:** Keep the usage record when an AI call is cancelled ([052a248](https://github.com/umbraco/Umbraco.AI/commit/052a248384fc91237ee48c79c76d9baa809e95d2)), closes [#531](https://github.com/umbraco/Umbraco.AI/issues/531)
* **core:** Link nested AI calls to their parent audit entry ([e698167](https://github.com/umbraco/Umbraco.AI/commit/e69816715f0d61583d1d1e8e4f274632317f948b)), closes [#529](https://github.com/umbraco/Umbraco.AI/issues/529)
* **core:** Make guardrail rule list and editor text translatable ([1cfbbf0](https://github.com/umbraco/Umbraco.AI/commit/1cfbbf0afdf975bf9ebdc2e5433516f8403aa8cb))
* **core:** Make test variation fields optional so they inherit from the test ([f4bc438](https://github.com/umbraco/Umbraco.AI/commit/f4bc438e1f79e65e0ea7ca47d7b678cbe2a4628a)), closes [#508](https://github.com/umbraco/Umbraco.AI/issues/508)
* **core:** Open the editor when clicking a guardrail rule, grader or variation row ([a2de700](https://github.com/umbraco/Umbraco.AI/commit/a2de700c5332f34c9c05e88cff6331d651c5235f)), closes [#501](https://github.com/umbraco/Umbraco.AI/issues/501)
* **core:** Open the mock entity editor when clicking its row ([f191ac3](https://github.com/umbraco/Umbraco.AI/commit/f191ac3b7e12eb544030bad4d5a9a769146d14f5))
* **core:** Put Umbraco AI trace tags on the call's own gen_ai span ([e8d0bb9](https://github.com/umbraco/Umbraco.AI/commit/e8d0bb9519d928cc793f5f1725b77bb679b8023d)), closes [#562](https://github.com/umbraco/Umbraco.AI/issues/562)
* **core:** Re-register the block entity adapter for prompts, kept out of Copilot detection ([a972fac](https://github.com/umbraco/Umbraco.AI/commit/a972fac4991a3e53f8b0c5c7b67b263bafc7b236)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343) [#514](https://github.com/umbraco/Umbraco.AI/issues/514)
* **core:** Read a stored usage status number as failed, not as an unknown status ([025543d](https://github.com/umbraco/Umbraco.AI/commit/025543d910cb819f3fab3edf957ac4aae42e522d)), closes [#541](https://github.com/umbraco/Umbraco.AI/issues/541)
* **core:** Record guardrail-blocked calls as Blocked in usage analytics ([72b63ed](https://github.com/umbraco/Umbraco.AI/commit/72b63ed9fed4f23cbb0a2a7df62d8877eb47f70a))
* **core:** Record non-streamed chat responses that end on a provider error as failed ([3e3bbb4](https://github.com/umbraco/Umbraco.AI/commit/3e3bbb4833b7dd2dafa948560f805889c7b2024b))
* **core:** Record who authored each version separately from who archived it ([84abe6a](https://github.com/umbraco/Umbraco.AI/commit/84abe6ae58cdeb27cf54dcddda8eaffbe63fe065)), closes [#497](https://github.com/umbraco/Umbraco.AI/issues/497)
* **core:** Report chat responses that end on a provider error as failed in Executed notifications ([ad70d7e](https://github.com/umbraco/Umbraco.AI/commit/ad70d7ef1d252f1cea38d9f874656edce8094f4e))
* **core:** Show all recorded usage on the dashboard while aggregation catches up ([47bcb84](https://github.com/umbraco/Umbraco.AI/commit/47bcb844aa2dd0a93c3709a1487d6edcbfc9f2c7)), closes [#530](https://github.com/umbraco/Umbraco.AI/issues/530)
* **core:** Show each profile's model in the profile picker ([f4e215a](https://github.com/umbraco/Umbraco.AI/commit/f4e215a95ab2d643eb23158d6e8b77add67caefa)), closes [#504](https://github.com/umbraco/Umbraco.AI/issues/504)
* **core:** Show readable phase and action labels on guardrail rules ([d794dfe](https://github.com/umbraco/Umbraco.AI/commit/d794dfef646294e67a4f082118724489690b3d89)), closes [#502](https://github.com/umbraco/Umbraco.AI/issues/502)
* **core:** Stop empty variation fields overriding the test's values ([e13c9be](https://github.com/umbraco/Umbraco.AI/commit/e13c9be00c8e831f8bab8dee26718707a0d8c59a)), closes [#508](https://github.com/umbraco/Umbraco.AI/issues/508)
* **core:** Use clearer embedding and speech-to-text icons ([b021f36](https://github.com/umbraco/Umbraco.AI/commit/b021f364a42dc18a55c018134365b38e18c9b181))
* **core:** Wait for every hour of a day before rolling it up ([54f138a](https://github.com/umbraco/Umbraco.AI/commit/54f138a6948ce367d35939e695cf2458841f8f32))

## [17.5.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.5.1...Umbraco.AI@17.5.2) (2026-10-07)

### fix

* **core:** Don't require AI section access for shared picker lookups ([8b54a2c](https://github.com/umbraco/Umbraco.AI/commit/8b54a2ce5a1265e4435b8bfb308892997284570c)), closes [#509](https://github.com/umbraco/Umbraco.AI/issues/509)
* **ui:** Rename analytics Dashboard tab to Usage ([4d27294](https://github.com/umbraco/Umbraco.AI/commit/4d272943ffdbcdcd7028bf8cb92a17a9f1ab6105))

## [17.5.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.5.0...Umbraco.AI@17.5.1) (2026-10-06)

### fix

* **core:** Stop content write tools wiping pickers and dropdowns on save ([be33d5d](https://github.com/umbraco/Umbraco.AI/commit/be33d5ded4918fa53f9ab9823d7077afbb34652e))
* **core:** Content value tools now use the item's only culture when none is given, or return an error listing the available cultures
* **core:** `set_umbraco_content_value` now restores the previous value and returns an error when a value in the wrong shape would be saved as empty

## [17.5.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.4.0...Umbraco.AI@17.5.0) (2026-10-05)

### feat

* **core,agent:** Add tool executing and executed notifications ([772daf0](https://github.com/umbraco/Umbraco.AI/commit/772daf016f8365dc2149592b46c44bf397b35957))

### fix

* **core,copilot:** Respect culture variance for values inside blocks ([a107b6c](https://github.com/umbraco/Umbraco.AI/commit/a107b6c2f7bac6ee110fbb3cd8c5fe3b0f2de8ef)), closes [#450](https://github.com/umbraco/Umbraco.AI/issues/450)
* **core:** Report failed typed tools as failed in AIToolExecutedNotification ([41c6841](https://github.com/umbraco/Umbraco.AI/commit/41c6841f0928769a4d3e607bdac069d3eafa4304))
* **core:** Send the chat profile's system prompt to the model ([8c48786](https://github.com/umbraco/Umbraco.AI/commit/8c487860c1d3af2bd372fd9d72e95f08c9adde04))
* **imagegeneration:** Record token usage on image generation audit-log entries ([ff6ad49](https://github.com/umbraco/Umbraco.AI/commit/ff6ad4940bd4a5a1688989643912c406351a5296)), closes [#473](https://github.com/umbraco/Umbraco.AI/issues/473)

## [17.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.4.0-rc.4...Umbraco.AI@17.4.0) (2026-10-01)

### feat

* **core,agent:** Only interrupt the editor for actions they can't undo themselves ([2013142](https://github.com/umbraco/Umbraco.AI/commit/2013142d2b471f42e56270fe71d7033e300263fd))
* **core:** Allow text and Office file extensions through the Umbraco media resolver ([989f9a7](https://github.com/umbraco/Umbraco.AI/commit/989f9a7e7ae85ddb925beddf6002aca8c8cc22c2))
* **core:** Extract file content when a Media entity is the active Copilot context ([bd43144](https://github.com/umbraco/Umbraco.AI/commit/bd431446cc4bf18e15fea2a3c08e1f85f0a71a09))
* **core:** Extract text from plain-text file attachments (csv, txt, md) ([a5c6d5f](https://github.com/umbraco/Umbraco.AI/commit/a5c6d5f6bac02ce7cfc9d1443993cc6adf018758))
* **settings,agent-ui,prompt,deploy:** Add a setting to control the AI disclosure notice ([88b47bf](https://github.com/umbraco/Umbraco.AI/commit/88b47bfe514728619f741ca1b28711b7b32b2742))
* **settings,agent-ui,prompt:** Make the AI disclosure notice dismissible per location ([09371e9](https://github.com/umbraco/Umbraco.AI/commit/09371e976be664a05b3a15b0e0b0eb6177aab706))

### fix

* **agent,core:** Make client-ready dual-reachable to fix hanging agent-load promise ([5107b19](https://github.com/umbraco/Umbraco.AI/commit/5107b19a97329a0d49e0828685fddfd63cf1d477))
* **agent,frontend:** Show text instead of raw keys in agent delete prompts and labels ([a48e1e1](https://github.com/umbraco/Umbraco.AI/commit/a48e1e174dcea17f4802072b812d0d099b4854b3))
* **core,agent,copilot:** Add missing tool and surface translations ([c8e4de1](https://github.com/umbraco/Umbraco.AI/commit/c8e4de1b9abf4a1277f488f263798155349a5446)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core,agent:** Turn on throwOnError so a failed request always shows a notification ([f298972](https://github.com/umbraco/Umbraco.AI/commit/f29897201dd618604d709beaf73cb00bfbceba60))
* **core:** Actually fix block labels in the Copilot context selector ([3fb4c85](https://github.com/umbraco/Umbraco.AI/commit/3fb4c853bc333cdc64efcd0d456c5624666e3efd)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)
* **core:** Add translations for the content and media write tools ([fda4384](https://github.com/umbraco/Umbraco.AI/commit/fda4384875ecca2e3587720de86d1aaa473f3277)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core:** Contribute the entity the user actually selected, not the last-detected one ([4b1ac47](https://github.com/umbraco/Umbraco.AI/commit/4b1ac47248b545071f4d5f9750ceda57ff34161e))
* **core:** Disable the block entity adapter in the Copilot context selector ([95042ec](https://github.com/umbraco/Umbraco.AI/commit/95042ec6537d66d1aa669688e57c80f9040b8817)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)
* **core:** Ensure an Umbraco context exists for content read tools ([acc37f6](https://github.com/umbraco/Umbraco.AI/commit/acc37f6234f34973fd985e772ab4c2988f959792))
* **core:** Fail audit logs left Running after the process stops mid-call ([fd52ffc](https://github.com/umbraco/Umbraco.AI/commit/fd52ffc59613ac6f4e127d90cf8ecb2746a2a44b)), closes [#442](https://github.com/umbraco/Umbraco.AI/issues/442)
* **core:** Fall back to metadata-only context when file extraction throws ([702187e](https://github.com/umbraco/Umbraco.AI/commit/702187ea69fb5bc24480dee31dd32656d627ed2c))
* **core:** Fall back to tool/scope names when no localization key exists ([a441563](https://github.com/umbraco/Umbraco.AI/commit/a441563a815a142a9ed6d8ac9ba5cc201171be7c)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core:** Give each block its own label in the Copilot context selector ([aa2e44d](https://github.com/umbraco/Umbraco.AI/commit/aa2e44d67245392b59ec9abe2936bc272269bea1))
* **core:** Log a guardrail-blocked audit entry as a warning, not an error ([f0d19c9](https://github.com/umbraco/Umbraco.AI/commit/f0d19c967d2721e75eb1c51f21f7a623fb4c4e25))
* **core:** Make streaming post-generate guardrails actually block/redact ([0aee07a](https://github.com/umbraco/Umbraco.AI/commit/0aee07abb76cc0c057e3cbc4cdcc2d5bb714a7eb))
* **core:** Normalize JsonElement content-tool values before they reach FromEditor ([9509973](https://github.com/umbraco/Umbraco.AI/commit/9509973bcbb9fca547a41aa56990aa526d4844ba)), closes [#408](https://github.com/umbraco/Umbraco.AI/issues/408)
* **core:** Record a streamed call as failed when it ends on a provider error ([5d4c68f](https://github.com/umbraco/Umbraco.AI/commit/5d4c68f9766a522542482214d158c63cf17f79c8))
* **core:** Reject removing a block-grid block nested in an area ([71037d7](https://github.com/umbraco/Umbraco.AI/commit/71037d750d7f938c8262f17f5700240563ef747a)), closes [#397](https://github.com/umbraco/Umbraco.AI/issues/397)
* **core:** Resolve media UDIs in the media resolver ([1ec0e79](https://github.com/umbraco/Umbraco.AI/commit/1ec0e791e66fe41418314c722895e7c81e4afcce))
* **core:** RichTextPropertyValueHandler used the wrong blocks layout key ([52f7284](https://github.com/umbraco/Umbraco.AI/commit/52f72842fd1a44d1bb886f3ab60abaacbed8c4bc))
* **core:** Run audit-log cleanup hourly so stale Running entries clear sooner ([b510031](https://github.com/umbraco/Umbraco.AI/commit/b5100313ae1b45bf72fdf9acb291e5d18f85e93a))
* **core:** Skip the blocking file-extraction path when there's no HttpContext ([28a90a8](https://github.com/umbraco/Umbraco.AI/commit/28a90a8fcdb857adf4e5f6a93ae8ff00c7225ba8)), closes [#340](https://github.com/umbraco/Umbraco.AI/issues/340)
* **core:** Source the media context extraction gate from the real file, not its display name ([59b0225](https://github.com/umbraco/Umbraco.AI/commit/59b0225bea5bd89776a97b0b7172c8a4c51d17e8))
* **core:** Stop negated test graders turning grader errors into passes ([d3cd51c](https://github.com/umbraco/Umbraco.AI/commit/d3cd51cc335d56a37a89a7d7213f8bd464143c5d)), closes [#429](https://github.com/umbraco/Umbraco.AI/issues/429)
* **core:** Stop the media context path resolving files and transcribing audio needlessly ([7393604](https://github.com/umbraco/Umbraco.AI/commit/73936049e8a255fe05c9a8c1e8815565f49bd17f))
* **core:** Stop untyped tools leaking a boolean-schema 'args' property ([6c89836](https://github.com/umbraco/Umbraco.AI/commit/6c8983600eb29a37172ba8ccfcf5eed232103697))
* **core:** Strip BOM and add extension-based MIME fallback for file attachments ([24dd1c3](https://github.com/umbraco/Umbraco.AI/commit/24dd1c3d5733f89f6a3537812301b858b7efeaeb))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([1030097](https://github.com/umbraco/Umbraco.AI/commit/10300979802a28f8da0f648035162b7854323f53))

### refactor

* **core,agent:** Replace async runtime-context plumbing with a sync file-extraction path ([a7fc182](https://github.com/umbraco/Umbraco.AI/commit/a7fc1827665db9b78f5747fdd87eaafe98ef1a17))
* **core:** Add async entity-formatting dispatch alongside the sync one ([bcc1773](https://github.com/umbraco/Umbraco.AI/commit/bcc1773045438ced3b17fde0e29473fc8bcdb4cd))
* **core:** Add async runtime-context contributor pipeline alongside the sync one ([e75022d](https://github.com/umbraco/Umbraco.AI/commit/e75022d9b0bd2a9be6e471e625881197abd39028))
* **core:** Extract shared file-processing truncation constant ([943af7a](https://github.com/umbraco/Umbraco.AI/commit/943af7a73c29266bac2c49fcd1449c4daef0394a))
* **core:** Wire SerializedEntityContributor to the async formatting path ([b9000b5](https://github.com/umbraco/Umbraco.AI/commit/b9000b5cdb591871b6247ad023313fa46cbcaa17))
* **frontend,agent-ui,prompt:** Share one disclosure notice component ([2868eb3](https://github.com/umbraco/Umbraco.AI/commit/2868eb3f4d94ca6f4bb45e8244c37529692a33aa))

## [17.4.0-rc.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.4.0-rc.3...Umbraco.AI@17.4.0-rc.4) (2026-09-16)

### feat

* **core:** Separate audit log message blocks with clear headers and spacing ([4d2d224](https://github.com/umbraco/Umbraco.AI/commit/4d2d22425eefa3e7adbd1fc4c21b75d121b8ff45))

### fix

* **core:** Disable the block entity adapter in the Copilot context selector ([c066322](https://github.com/umbraco/Umbraco.AI/commit/c066322c632fc9616ded3bb74edc3c064bb23dbf)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)

## [17.4.0-rc.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.4.0-rc.2...Umbraco.AI@17.4.0-rc.3) (2026-09-10)

### fix

* **core:** Actually fix block labels in the Copilot context selector ([9fa53c4](https://github.com/umbraco/Umbraco.AI/commit/9fa53c4d8169671734f6cf35117acc4fcb75a80d)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)
* **core:** Contribute the entity the user actually selected, not the last-detected one ([1d2d2b9](https://github.com/umbraco/Umbraco.AI/commit/1d2d2b9652b49215976c4d468dcd5155fd728598))
* **core:** Ensure an Umbraco context exists for content read tools ([962be55](https://github.com/umbraco/Umbraco.AI/commit/962be55580e96a817406e7e3adc4bd65537bec70))
* **core:** Give each block its own label in the Copilot context selector ([36f085d](https://github.com/umbraco/Umbraco.AI/commit/36f085dde442efd8b86834dc166e9f9f49793f83))
* **core:** Let get_umbraco_content enrich from Automate automations too ([7e3807b](https://github.com/umbraco/Umbraco.AI/commit/7e3807b9200583a84fd8a02f22bd9752bc009da0))
* **core:** Make set/add/clear/remove/move content-value tools patch instead of wiping properties ([f2bca51](https://github.com/umbraco/Umbraco.AI/commit/f2bca513c10dad06d3223ab136f6565b8aff9543))
* **core:** Turn on throwOnError so a failed request always shows a notification ([24684d0](https://github.com/umbraco/Umbraco.AI/commit/24684d039ac6e0f41fc61d446925c7e8c312841e)), closes [#334](https://github.com/umbraco/Umbraco.AI/issues/334)
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([16731d5](https://github.com/umbraco/Umbraco.AI/commit/16731d503e14e622c923fafe913e050863e541d1))

## [17.4.0-rc.2](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.4.0-rc.1...Umbraco.AI@17.4.0-rc.2) (2026-08-21)

### fix

* **core:** Make update_umbraco_content patch instead of silently wiping properties ([1638085](https://github.com/umbraco/Umbraco.AI/commit/1638085952603d69fd42f37684c8233006e67ec7))
* **core:** Resolve the parent's name in create_umbraco_content/media descriptions ([a1d72b9](https://github.com/umbraco/Umbraco.AI/commit/a1d72b9c9e0805da38b5295bca5ea09b7519231a))

## [17.4.0-rc.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.3.0...Umbraco.AI@17.4.0-rc.1) (2026-08-11)

## [17.3.5](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.3.4...Umbraco.AI@17.3.5) (2026-09-24)

### fix

* **core,agent,copilot:** Add missing tool and surface translations ([c8e4de1](https://github.com/umbraco/Umbraco.AI/commit/c8e4de1b9abf4a1277f488f263798155349a5446)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core:** Disable the block entity adapter in the Copilot context selector ([95042ec](https://github.com/umbraco/Umbraco.AI/commit/95042ec6537d66d1aa669688e57c80f9040b8817)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)
* **core:** Fall back to tool/scope names when no localization key exists ([a441563](https://github.com/umbraco/Umbraco.AI/commit/a441563a815a142a9ed6d8ac9ba5cc201171be7c)), closes [#413](https://github.com/umbraco/Umbraco.AI/issues/413)
* **core:** Make streaming post-generate guardrails actually block/redact ([0aee07a](https://github.com/umbraco/Umbraco.AI/commit/0aee07abb76cc0c057e3cbc4cdcc2d5bb714a7eb))
* **core:** Reject removing a block-grid block nested in an area ([71037d7](https://github.com/umbraco/Umbraco.AI/commit/71037d750d7f938c8262f17f5700240563ef747a)), closes [#397](https://github.com/umbraco/Umbraco.AI/issues/397)
* **core:** RichTextPropertyValueHandler used the wrong blocks layout key ([52f7284](https://github.com/umbraco/Umbraco.AI/commit/52f72842fd1a44d1bb886f3ab60abaacbed8c4bc))
* **core:** Stop untyped tools leaking a boolean-schema 'args' property ([6c89836](https://github.com/umbraco/Umbraco.AI/commit/6c8983600eb29a37172ba8ccfcf5eed232103697))

## [17.3.4](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.3.3...Umbraco.AI@17.3.4) (2026-09-10)

### fix

* **core:** Actually fix block labels in the Copilot context selector ([3fb4c85](https://github.com/umbraco/Umbraco.AI/commit/3fb4c853bc333cdc64efcd0d456c5624666e3efd)), closes [#343](https://github.com/umbraco/Umbraco.AI/issues/343)

## [17.3.3](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.3.1...Umbraco.AI@17.3.3) (2026-09-10)

### feat

* **core:** Allow text and Office file extensions through the Umbraco media resolver ([989f9a7](https://github.com/umbraco/Umbraco.AI/commit/989f9a7e7ae85ddb925beddf6002aca8c8cc22c2))
* **core:** Extract file content when a Media entity is the active Copilot context ([bd43144](https://github.com/umbraco/Umbraco.AI/commit/bd431446cc4bf18e15fea2a3c08e1f85f0a71a09))
* **core:** Extract text from plain-text file attachments (csv, txt, md) ([a5c6d5f](https://github.com/umbraco/Umbraco.AI/commit/a5c6d5f6bac02ce7cfc9d1443993cc6adf018758))

### fix

* **agent,core:** Make client-ready dual-reachable to fix hanging agent-load promise ([5107b19](https://github.com/umbraco/Umbraco.AI/commit/5107b19a97329a0d49e0828685fddfd63cf1d477))
* **core,agent:** Turn on throwOnError so a failed request always shows a notification ([f298972](https://github.com/umbraco/Umbraco.AI/commit/f29897201dd618604d709beaf73cb00bfbceba60))
* **core:** Contribute the entity the user actually selected, not the last-detected one ([4b1ac47](https://github.com/umbraco/Umbraco.AI/commit/4b1ac47248b545071f4d5f9750ceda57ff34161e))
* **core:** Ensure an Umbraco context exists for content read tools ([acc37f6](https://github.com/umbraco/Umbraco.AI/commit/acc37f6234f34973fd985e772ab4c2988f959792))
* **core:** Fall back to metadata-only context when file extraction throws ([702187e](https://github.com/umbraco/Umbraco.AI/commit/702187ea69fb5bc24480dee31dd32656d627ed2c))
* **core:** Give each block its own label in the Copilot context selector ([aa2e44d](https://github.com/umbraco/Umbraco.AI/commit/aa2e44d67245392b59ec9abe2936bc272269bea1))
* **core:** Skip the blocking file-extraction path when there's no HttpContext ([28a90a8](https://github.com/umbraco/Umbraco.AI/commit/28a90a8fcdb857adf4e5f6a93ae8ff00c7225ba8)), closes [#340](https://github.com/umbraco/Umbraco.AI/issues/340)
* **core:** Source the media context extraction gate from the real file, not its display name ([59b0225](https://github.com/umbraco/Umbraco.AI/commit/59b0225bea5bd89776a97b0b7172c8a4c51d17e8))
* **core:** Stop the media context path resolving files and transcribing audio needlessly ([7393604](https://github.com/umbraco/Umbraco.AI/commit/73936049e8a255fe05c9a8c1e8815565f49bd17f))
* **core:** Strip BOM and add extension-based MIME fallback for file attachments ([24dd1c3](https://github.com/umbraco/Umbraco.AI/commit/24dd1c3d5733f89f6a3537812301b858b7efeaeb))
* **frontend,agent,agent-ui:** Stop custom elements double-registering in the backoffice ([1030097](https://github.com/umbraco/Umbraco.AI/commit/10300979802a28f8da0f648035162b7854323f53))

## [17.3.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.3.0...Umbraco.AI@17.3.1) (2026-08-17)

### fix

* **core,agent,prompt,copilot:** Stop leaking internal components into the shared entry file (#326) ([41f3d61](https://github.com/umbraco/Umbraco.AI/commit/41f3d61d6915bbfcaa461b8cd57e7030fc0a4f0a)), closes [#326](https://github.com/umbraco/Umbraco.AI/issues/326) [#324](https://github.com/umbraco/Umbraco.AI/issues/324)

### ⚠ BREAKING CHANGE

* **core,frontend,openai:** `AIImageGenerationProfileSettings.Quality` and `.Style` are removed, along
with their
API model properties and editor fields. Quality and Style now live under the provider's own
settings
on the profile editor. Values stored under the old shape are ignored and need re-entering
there.
Image generation is experimental — gated by `UMBRACOAI_IMAGEGEN` and the
`Umbraco:AI:Experimental:ImageGeneration` flag — so this ships without an obsolete shim.

No data migration: the target keys belong to a provider's schema, and a core migration
writing
provider-specific keys would put vendor knowledge in core, which is the coupling this whole
design

### feat

* **core,anthropic,frontend:** Add Anthropic prompt caching and cached-token reporting (v17 backport) (#296) ([42fe957](https://github.com/umbraco/Umbraco.AI/commit/42fe957f4e350ff7d83ea8e791d53ac54207c982)), closes [#296](https://github.com/umbraco/Umbraco.AI/issues/296) [#295](https://github.com/umbraco/Umbraco.AI/issues/295) [#291](https://github.com/umbraco/Umbraco.AI/issues/291)
* **core,frontend:** Mask sensitive field values by default (v17 backport) (#294) ([e6d17f2](https://github.com/umbraco/Umbraco.AI/commit/e6d17f210f9631995ca339e31127d92409035c3f)), closes [#294](https://github.com/umbraco/Umbraco.AI/issues/294)
* **core,frontend,openai:** Drive the image size field from the model's declared sizes (#280) ([371cb53](https://github.com/umbraco/Umbraco.AI/commit/371cb5335ba4b53127e54bca26e0b0de55e3588f)), closes [#280](https://github.com/umbraco/Umbraco.AI/issues/280)
* **core,frontend,openai:** Move image quality and style to capability settings (#282) ([b7f462a](https://github.com/umbraco/Umbraco.AI/commit/b7f462a3ce01190727dedf809738cafc0274127a)), closes [#282](https://github.com/umbraco/Umbraco.AI/issues/282) [#275](https://github.com/umbraco/Umbraco.AI/issues/275) [#277](https://github.com/umbraco/Umbraco.AI/issues/277)
* **core,openai,anthropic,amazon,frontend:** Enforce per-model declarations in core [v17 backport] (#284) ([6c6ff0e](https://github.com/umbraco/Umbraco.AI/commit/6c6ff0effa14b232b0126e7957c1a08d9ab2f49e)), closes [#284](https://github.com/umbraco/Umbraco.AI/issues/284)
* **core,openai,anthropic:** Add provider-declared, model-aware capability settings (#270) ([a86199d](https://github.com/umbraco/Umbraco.AI/commit/a86199da8612ca03939ec7297934177f201861ef)), closes [#270](https://github.com/umbraco/Umbraco.AI/issues/270) [#269](https://github.com/umbraco/Umbraco.AI/issues/269)
* **core,providers:** Extend capability settings to every capability (#276) ([59e6548](https://github.com/umbraco/Umbraco.AI/commit/59e65486e9ac827abfb265e5ec4a1080c11713d4)), closes [#276](https://github.com/umbraco/Umbraco.AI/issues/276) [#269](https://github.com/umbraco/Umbraco.AI/issues/269)

### fix

* **core,agent:** Pass the real filename to file processing handlers ([85a9292](https://github.com/umbraco/Umbraco.AI/commit/85a92927c6f44bfb2182b6fed00fe464c2adeb28)), closes [#304](https://github.com/umbraco/Umbraco.AI/issues/304)
* **core,agent:** Suppress execution-context flow for recurring hosted services ([680fc53](https://github.com/umbraco/Umbraco.AI/commit/680fc53e945113cb9e0e6acdea59dad6c66ff7d4)), closes [#22331](https://github.com/umbraco/Umbraco.AI/issues/22331)
* **core,copilot-workspace:** Stop the workspace store refetching its own write ([0924e94](https://github.com/umbraco/Umbraco.AI/commit/0924e94a444325846e1d3dcf6a51a1c0d44f8857))
* **core,copilot:** Persist contextual copilot history by keying on the reactive entity unique ([4b5c1fa](https://github.com/umbraco/Umbraco.AI/commit/4b5c1faf1439606f0ed8901ee69536570d73d61d))
* **core:** Don't require AI section access for property value operations (#310) ([3d14a58](https://github.com/umbraco/Umbraco.AI/commit/3d14a58062ba0f60751943ed596a235dba1ef51e)), closes [#310](https://github.com/umbraco/Umbraco.AI/issues/310) [#306](https://github.com/umbraco/Umbraco.AI/issues/306)

## [17.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.1.1...Umbraco.AI@17.2.0) (2026-07-27)

### feat

* Add embeddable knowledge sets for LLM integration (v17 backport) (#253) ([6e87b44](https://github.com/umbraco/Umbraco.AI/commit/6e87b44d8548532c0edbaeaff6e1826880c169e0)), closes [#253](https://github.com/umbraco/Umbraco.AI/issues/253) [#252](https://github.com/umbraco/Umbraco.AI/issues/252)
* **core,prompt:** Simplified property value transformers for AI Prompt generation ([9203299](https://github.com/umbraco/Umbraco.AI/commit/92032996fb04596a240279b1fe9ce7aa9152f8a4)), closes [#249](https://github.com/umbraco/Umbraco.AI/issues/249)

## [17.1.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.1.0...Umbraco.AI@17.1.1) (2026-07-13)

### fix

* **core:** Differentiate AI transport failure messages ([2c323e9](https://github.com/umbraco/Umbraco.AI/commit/2c323e911517bdb5216151605ebc28a71cfe23a4)), closes [#240](https://github.com/umbraco/Umbraco.AI/issues/240)

## [17.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@17.0.0...Umbraco.AI@17.1.0) (2026-07-06)

### feat

* **core:** Add capability-agnostic IAIOperationTracker ([e49f46d](https://github.com/umbraco/Umbraco.AI/commit/e49f46d975ef8c92e051abaee59496f477eca0c8))
* **imagegeneration:** Add experimental image generation capability ([33f9cb1](https://github.com/umbraco/Umbraco.AI/commit/33f9cb1ecc4c46485266095ff9484d492523a5e7)), closes [#195](https://github.com/umbraco/Umbraco.AI/issues/195)

### fix

* **api,agent:** Honor [JsonStringEnumMemberName] in OpenAPI enum schemas ([7af369a](https://github.com/umbraco/Umbraco.AI/commit/7af369af52bcce1bf597b04ea0b40dacb837fb38)), closes [#209](https://github.com/umbraco/Umbraco.AI/issues/209)
* **api:** Regenerate core and prompt OpenAPI clients ([fa45596](https://github.com/umbraco/Umbraco.AI/commit/fa455963b83f08b2096a63f56c3f2352dd57f40c)), closes [#215](https://github.com/umbraco/Umbraco.AI/issues/215)
* **core:** Read embedding audit metadata from the runtime context ([461b6e5](https://github.com/umbraco/Umbraco.AI/commit/461b6e543260448cdc332dad4b7af1330380dc68))
* **core:** Record usage for token-less and failed operations across all capabilities ([8473a9f](https://github.com/umbraco/Umbraco.AI/commit/8473a9f51667d6b2b35ce3ce437b6149c1ad2e1e))
* **imagegeneration:** Don't require an alias for GetSupportedModelsAsync ([48c2305](https://github.com/umbraco/Umbraco.AI/commit/48c23056531c020f96374bcc6048fbb840a38029))
* **imagegeneration:** Make tracking middleware DI-constructable ([e1f9d03](https://github.com/umbraco/Umbraco.AI/commit/e1f9d03a09b329898c22b2395160b3199dab8ae1)), closes [#195](https://github.com/umbraco/Umbraco.AI/issues/195) [#224](https://github.com/umbraco/Umbraco.AI/issues/224)

## [17.0.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.14.0...Umbraco.AI@17.0.0) (2026-06-22)

### feat

* **core,agent,prompt,search:** Use dedicated connection for custom AI connection strings ([ca01d98](https://github.com/umbraco/Umbraco.AI/commit/ca01d98c4c76b471c736a47659cfcab99a3733bd)), closes [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)
* **core,agent:** Track extension point adoption with system/custom classification ([4029503](https://github.com/umbraco/Umbraco.AI/commit/402950308b2e5f1d717eeb48fdcaefbe9f4aa337))
* **core,agent:** Track per-surface agent counts for surface adoption ([76a762d](https://github.com/umbraco/Umbraco.AI/commit/76a762d3829763ea908968897aa5dda7f4761257))
* **core,prompt,agent:** Add usage-by-feature telemetry and generic extension sweep ([df287c7](https://github.com/umbraco/Umbraco.AI/commit/df287c7d9767ccc6273a78a256ac3244a1ac9b7c))
* **core:** Add tests feature adoption to usage telemetry ([8be697d](https://github.com/umbraco/Umbraco.AI/commit/8be697d62fc12bfde1df1ed9135e9f7e27e618f4))
* **core:** Add usage telemetry provider for CMS telemetry report ([a4b6eeb](https://github.com/umbraco/Umbraco.AI/commit/a4b6eebfbe4c10709e8898eabdccc9c35f19226c))
* **core:** Drop model family tracking from usage telemetry ([7af6040](https://github.com/umbraco/Umbraco.AI/commit/7af60407277f5cebf5aa3dc8aa9131a70798783a))
* **core:** Track context picker adoption funnel in usage telemetry ([0bd4ff7](https://github.com/umbraco/Umbraco.AI/commit/0bd4ff7db8aac15ad20b59334de19adc794577e3))
* **core:** Track guardrail evaluators and test graders in usage telemetry ([72b7cca](https://github.com/umbraco/Umbraco.AI/commit/72b7cca363fc8f563c04a910e91b324f3ee07326))

### fix

* **core,agent:** Restrict system extension classification to Umbraco.AI assemblies ([87d66b3](https://github.com/umbraco/Umbraco.AI/commit/87d66b35b29cbccd687f30bae88e4aa45a6d7d70))
* **core:** bind multimodal chat contentParts via $type discriminator ([76fb9b1](https://github.com/umbraco/Umbraco.AI/commit/76fb9b143e8099d516a1c7c11e789ccd25cc92ef))
* **core:** return 422 for guardrail-blocked chat completions instead of 500 ([78da79d](https://github.com/umbraco/Umbraco.AI/commit/78da79d0b9113a73545ef326b6ceb72382814e89))
* **frontend:** Dispatch reload events from delete actions ([e183814](https://github.com/umbraco/Umbraco.AI/commit/e1838141c49bd57fa3984e6a4f6c8172febe335a))
* **frontend:** Reload collection once after delete to prevent stale rows ([012982c](https://github.com/umbraco/Umbraco.AI/commit/012982c9889505ba8408d4209f4bd7673b8dc4d8))
* **providers, agent, anthropic:** Classify provider errors for friendly chat messages ([8f71209](https://github.com/umbraco/Umbraco.AI/commit/8f712099ca3479774e7d011152ed93276642e8dd)), closes [#174](https://github.com/umbraco/Umbraco.AI/issues/174) [#174](https://github.com/umbraco/Umbraco.AI/issues/174)
* **providers, agent, anthropic:** Route error classification through per-provider client decorators ([3c9b8d6](https://github.com/umbraco/Umbraco.AI/commit/3c9b8d655e87219927e33dee921e057392fd13e7)), closes [#174](https://github.com/umbraco/Umbraco.AI/issues/174)

## [1.14.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.13.0...Umbraco.AI@1.14.0) (2026-06-04)

### ⚠ BREAKING CHANGE

* **core:** $ configuration references are now default-deny. References
outside Umbraco:AI:Secrets / Umbraco:AI:Variables (e.g. $OpenAI:ApiKey) no
longer resolve. Move the values under those sections or add the prefix to
Umbraco:AI:AllowedConfigurationKeyPrefixes in app settings.

### feat

* **core:** Add default-deny allow-list for $ configuration references ([e813373](https://github.com/umbraco/Umbraco.AI/commit/e8133738a3e3e34139d0a03f833b4c595b500c6d))

### fix

* **core:** Support literal $ in editable-model settings via $$ escape ([26adf6e](https://github.com/umbraco/Umbraco.AI/commit/26adf6ef0d6e2c9c058d559448faa10c5f751490))
* **settings:** Route editable models through the editable model service ([979f384](https://github.com/umbraco/Umbraco.AI/commit/979f384b22bd631b1741c6ba4b862b401a130725))

## [1.13.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.12.0...Umbraco.AI@1.13.0) (2026-06-01)

### ⚠ BREAKING CHANGE

* **speechtotext:** IAIFileProcessingHandler.CanHandle(string) is now
CanHandleAsync(string, CancellationToken) so handler eligibility can depend on runtime
state (e.g. whether a default profile is configured), not just the MIME type.

### feat

* **speechtotext:** Transcribe uploaded audio files via the file-processing pipeline ([e3bccff](https://github.com/umbraco/Umbraco.AI/commit/e3bccff9a3392f5b002f4930967240f3c8417b2d))

## [1.12.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.11.0...Umbraco.AI@1.12.0) (2026-05-20)

### feat

* **core:** Expose AI section alias via public `Constants.Sections.AI` for cross-package consumers ([3378338](https://github.com/umbraco/Umbraco.AI/commit/3378338c818699ca6d919b14fe36ad636498f48f))
* **core:** Add `MediaKey` to `AIMediaContent` to enable per-node authorization of resolved media references ([3378338](https://github.com/umbraco/Umbraco.AI/commit/3378338c818699ca6d919b14fe36ad636498f48f))

## [1.11.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.10.1...Umbraco.AI@1.11.0) (2026-05-14)

### feat

* **core,copilot,deps:** Add schema-aware property tooling for agents ([418847a](https://github.com/umbraco/Umbraco.AI/commit/418847a118dbd15a290906f4cc6dd95d7a95a61a))
* **core:** Add first-party property value handlers ([68e18f9](https://github.com/umbraco/Umbraco.AI/commit/68e18f9948819c0339469a29962d34700955f1f2))
* **core:** Add property value dispatcher and handler contract ([3c9868c](https://github.com/umbraco/Umbraco.AI/commit/3c9868c5dbfef97db5eb52334f639383863effc1))
* **core:** Add save and publish to entity adapter contract ([ba42260](https://github.com/umbraco/Umbraco.AI/commit/ba422602e74fa459b3250bbcc18c4e7d136a3d84))
* **core:** Enrich block list/grid schemas with allowed element types ([99f7987](https://github.com/umbraco/Umbraco.AI/commit/99f7987b4cda82f390cbaab9c8473258def8db37))
* **core:** Expose property value operation endpoint ([804ba48](https://github.com/umbraco/Umbraco.AI/commit/804ba489e102b609cd61e1da35328edfb448bcc5))
* **core:** Localize entity-save and entity-publish scope labels ([3ed3c9b](https://github.com/umbraco/Umbraco.AI/commit/3ed3c9baeb6757154756751040d875edf6e1684a))
* **core:** Normalize ISO 8601 date values for the date-time editor ([4ef2dff](https://github.com/umbraco/Umbraco.AI/commit/4ef2dffcc841857d50cb693ddf886fdc33bebe62))

### fix

* **chat:** Register UsageDetails to UsageModel mapper ([fc5caf2](https://github.com/umbraco/Umbraco.AI/commit/fc5caf2d12f0c0565e53d185dc95f30066c59b01)), closes [#155](https://github.com/umbraco/Umbraco.AI/issues/155)
* **core:** Accept GUID input on get_content_type_schema and survive cache throws ([f2ecf67](https://github.com/umbraco/Umbraco.AI/commit/f2ecf673f6a13c8ca5dd545f295085ca15f93640))
* **core:** Deep-clone inner element-type schemas before attaching to enrichment tree ([5f24939](https://github.com/umbraco/Umbraco.AI/commit/5f24939716ec597f4b64085ed651247db9db0ff2))
* **core:** Guard prepareValueForEditor against pre-built block values ([0a8b175](https://github.com/umbraco/Umbraco.AI/commit/0a8b175f56424c07ea15741ca86ab7891b423b46))
* **core:** Refresh MediaPicker3 thumbnails after AI-driven value changes ([f9d26b8](https://github.com/umbraco/Umbraco.AI/commit/f9d26b8ecd669e2d9b7ebfffa9c3bd925b4c7e04))
* **core:** Register property value preparer manifests in the root bundle ([4dfeb15](https://github.com/umbraco/Umbraco.AI/commit/4dfeb152aa01adc9fea83d773f79a652736d25b1))
* **core:** Surface tool exceptions instead of opaque '[unknown:ErrorContent]' ([35489ce](https://github.com/umbraco/Umbraco.AI/commit/35489ceab0e0a93ec395a2f3f77761ac0c02fbce))
* **core:** Walk block items safely in published-value tool formatter ([e200e58](https://github.com/umbraco/Umbraco.AI/commit/e200e58a7e7ea739ede9208372a0e8224c3f545b))

### Internal

* Bump `Microsoft.Extensions.AI` minimum to 10.6.0.

## [1.10.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.10.0...Umbraco.AI@1.10.1) (2026-05-06)

### fix

* **core:** Handle Umbraco slider {from,to} object shape in double config fields ([a368263](https://github.com/umbraco/Umbraco.AI/commit/a3682631e8b5ff36e57da07ce182bd91b8378ceb)), closes [#146](https://github.com/umbraco/Umbraco.AI/issues/146)
* **core:** Honour active variant in prompt template variables on multi-variant documents ([d334c68](https://github.com/umbraco/Umbraco.AI/commit/d334c688c946bffe6db62dfe4920e2e0423a82ec))
* **frontend:** Avoid duplicate grader message and run validation across tabs ([be4215c](https://github.com/umbraco/Umbraco.AI/commit/be4215c478e26edef610f6de41e717f74648fb3d))
* **frontend:** Open variation editor modal via route registration ([38ef6f5](https://github.com/umbraco/Umbraco.AI/commit/38ef6f522b0d04bb0293e2c948fba051fbc8c566)), closes [#125](https://github.com/umbraco/Umbraco.AI/issues/125)
* **frontend:** Surface grader validation errors in test workspace ([0abbb69](https://github.com/umbraco/Umbraco.AI/commit/0abbb69e993a5fb87f8042f128e9043a8dc965d3))
* **frontend:** Use localization key prefix for grader validation message ([8329da5](https://github.com/umbraco/Umbraco.AI/commit/8329da53d48e7a117e9b136c8c79cd1377ae775a))

## [1.10.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.9.0...Umbraco.AI@1.10.0) (2026-04-30)

### feat

* **chat:** Add WithTools to AIChatBuilder for registered tool IDs ([6c2fe0e](https://github.com/umbraco/Umbraco.AI/commit/6c2fe0e7028f059162c57996f1f959d77a49f33b))
* **chat,agent,core:** Add With/Set Contexts and Guardrails on inline builders ([2e0c446](https://github.com/umbraco/Umbraco.AI/commit/2e0c446eacbb0bb14c836792322e10abdf152b87))

### fix

* **core:** Match Run button look to row actions ([d7d3445](https://github.com/umbraco/Umbraco.AI/commit/d7d3445d9ddbb4dd5e96f3ea01bbe0119a9b2913))
* **core:** Preserve null context overrides in test runs so profile contexts aren't suppressed ([c120f19](https://github.com/umbraco/Umbraco.AI/commit/c120f19942a036a2fe1c1e31633b361393480289))
* **core:** Prevent ambient scope leak from producer thread into background task queue worker ([52a2354](https://github.com/umbraco/Umbraco.AI/commit/52a2354436ca9f3b5dfa874ea68bef4b0dcedb3a))
* **core:** Show progress on test run button in collection view ([64a6f84](https://github.com/umbraco/Umbraco.AI/commit/64a6f841bf6d6ea9b7471f12efd1f5fc0916ad94))
* **core,agent,prompt:** Bind default response interceptors with silent 401 refresh on generated clients ([dd529ab](https://github.com/umbraco/Umbraco.AI/commit/dd529abae106c813ce8fe41c9b93792571e80517))
* **core,deps:** Provide entity context for actions bundle and bump CMS minimum to 17.3.0 ([342d3e1](https://github.com/umbraco/Umbraco.AI/commit/342d3e1ff10bf9e22be17b5c441a030e0327d4ab))

## [1.9.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.8.0...Umbraco.AI@1.9.0) (2026-04-16)

### feat

* **core:** Route-register mock entity editor modal for block grid support (#125) ([232284a](https://github.com/umbraco/Umbraco.AI/commit/232284ab9a879a433a69ab0037d71a742a4829d4)), closes [#125](https://github.com/umbraco/Umbraco.AI/issues/125)
* **core,prompt:** Add element context for blocks in prompt execution ([d7684bf](https://github.com/umbraco/Umbraco.AI/commit/d7684bf92a8ab3f5049d4aa9ffea8ace76580080))
* **core,prompt:** Image crop syntax + auto-downscale for AI prompts (#123) ([4e6f8c3](https://github.com/umbraco/Umbraco.AI/commit/4e6f8c3f1138074904dbf17cbe4569118589280f)), closes [#123](https://github.com/umbraco/Umbraco.AI/issues/123) [umbraco/Umbraco.AI#122](https://github.com/umbraco/Umbraco.AI/issues/122)
* **core:** Add frontend media entity adapter ([1bc2927](https://github.com/umbraco/Umbraco.AI/commit/1bc29277098c3f17a4c2e8494514a80b293b94d8))

### fix

* **core,prompt,agent,search:** Fix EF Core migrations failing on startup ([51069e9](https://github.com/umbraco/Umbraco.AI/commit/51069e955c96c4dba4b6cd43aa3634e7d5d5f930)), closes [#121](https://github.com/umbraco/Umbraco.AI/issues/121)
* **core:** Fix ContentContextResolver not resolving in backoffice API requests ([d9a948c](https://github.com/umbraco/Umbraco.AI/commit/d9a948c9ad93885a9b33898cb572153776f58cdd))
* **core:** Flatten typed tool args schema for Gemini compatibility ([c0407ab](https://github.com/umbraco/Umbraco.AI/commit/c0407ab8a1b9ab2cb46f26a564c10abf26a09b38))
* **core:** Make entity name optional in serialized entity contributors ([70d016e](https://github.com/umbraco/Umbraco.AI/commit/70d016ea38cf832bb1dfa81a15c5ee8e4c4b0613))
* **core:** Normalize legacy System.Data.SqlClient provider name ([f173790](https://github.com/umbraco/Umbraco.AI/commit/f1737901b8dd7d8abd6b65049b9acf3bc3150a05))

## [1.8.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.7.0...Umbraco.AI@1.8.0) (2026-04-08)

* Add custom connection string and per-product migrations history table (#117) ([237e545](https://github.com/umbraco/Umbraco.AI/commit/237e54568f6297a62d9649732735cfd248d25ca9)), closes [#117](https://github.com/umbraco/Umbraco.AI/issues/117) [umbraco/Umbraco-CMS#22133](https://github.com/umbraco/Umbraco-CMS/issues/22133)
* Add structured output support for chat and agents (#118) ([48f68d2](https://github.com/umbraco/Umbraco.AI/commit/48f68d29ff15bf6c80ce261fcd7037ddf9d513b4)), closes [#118](https://github.com/umbraco/Umbraco.AI/issues/118)

### feat

* **core,agent:** Add speech-to-text management API endpoint ([d92c550](https://github.com/umbraco/Umbraco.AI/commit/d92c550c4b62bcabb8c4a3aab24304827f759a3d))
* **core,embedding,speechtotext,frontend:** Standardize public API surface ([1d51516](https://github.com/umbraco/Umbraco.AI/commit/1d5151626ef5eb329f465a3b508776e5d310f07d))
* **core,prompt,anthropic:** Add structured output via M.E.AI and fix prompt display ([d267d2d](https://github.com/umbraco/Umbraco.AI/commit/d267d2d8cbcd6c7e9d42efb6e8ae32092e5582f1))
* **core:** Add default speech-to-text profile to settings UI ([39a24c0](https://github.com/umbraco/Umbraco.AI/commit/39a24c092ec6697273328d639e66d812e9d393e5))
* **core:** Add middleware pipeline for speech-to-text clients ([34460de](https://github.com/umbraco/Umbraco.AI/commit/34460de7826c64da4197b71f8558cb615f6a4555))
* **core:** Add SpeechToText capability abstractions ([733993a](https://github.com/umbraco/Umbraco.AI/commit/733993aecfa6c42133a3f6aba5aa581f171acab9))
* **core:** Add SpeechToText service, factory, middleware, and DI wiring ([b87461d](https://github.com/umbraco/Umbraco.AI/commit/b87461d01b25d82c6e1ecf83e9dc9bb1393c496a))
* **core:** Add STT profile settings to frontend type mapper and editor ([b294df0](https://github.com/umbraco/Umbraco.AI/commit/b294df072bee76c3ee1cf4f108bb18dba1cc2756))
* **core:** Add Tiptap Dictate toolbar button and shared SpeechToTextRecorder ([b8f5741](https://github.com/umbraco/Umbraco.AI/commit/b8f57414f31dcb711f9cf285f31904c0bd24d68c))
* **speechtotext,frontend:** Add UaiSpeechToTextController and standardize public API ([ae163dd](https://github.com/umbraco/Umbraco.AI/commit/ae163dd6ab41c69f3050d0715152a82097258073))
* **speechtotext:** Add builder API for inline speech-to-text with full observability ([50446bb](https://github.com/umbraco/Umbraco.AI/commit/50446bb935d57c06917c3addccc356bf57df7ac5))

### fix

* **api,core:** Preserve UTC DateTimeKind when serializing persisted datetimes ([31226f0](https://github.com/umbraco/Umbraco.AI/commit/31226f0c79b6136770d821a4a98fe6ebef9a10b3)), closes [#108](https://github.com/umbraco/Umbraco.AI/issues/108)
* **core:** Add ScopedProfileSpeechToTextClient for runtime context and hide empty audit fields ([4d94b2f](https://github.com/umbraco/Umbraco.AI/commit/4d94b2f9eb2fdf6d6d20144340865453569be3cd))
* **core:** Remove [FromForm] on IFormFile to fix Swashbuckle generation ([7ed2ef8](https://github.com/umbraco/Umbraco.AI/commit/7ed2ef897f6597894beeecfcb975a4e0ce2e93a7))
* **core:** Use temp FileStream for S2T to preserve audio format ([01af542](https://github.com/umbraco/Umbraco.AI/commit/01af542569ea5ce60b24164a94a8ce6c6093f00c))
* **embedding:** Add ScopedProfileEmbeddingGenerator for runtime context metadata ([40b3f53](https://github.com/umbraco/Umbraco.AI/commit/40b3f53c58adda3ae6cd12841599a640ac4c662c))
* **frontend:** Align embeddings API naming with chat and speech-to-text ([55373c4](https://github.com/umbraco/Umbraco.AI/commit/55373c48434d20edb18131f1d2ce8e9ffa5789be))
* **frontend:** Pass host to UaiAudioRecorder in voice button ([417691b](https://github.com/umbraco/Umbraco.AI/commit/417691b79bd66fbcd1f73dcf53f9d81bf7e34cee))
* **speechtotext,copilot:** Stop recording when copilot drawer closes ([194f01d](https://github.com/umbraco/Umbraco.AI/commit/194f01d4d493b07463f9a7becc880273b05be9d4))
* **speechtotext:** Auto-cancel recording when host is destroyed ([b4eeb5d](https://github.com/umbraco/Umbraco.AI/commit/b4eeb5d7b48812fee4648344510f9dfc31bb5572))
* **speechtotext:** Cancel recording when host element becomes hidden ([ca53dd0](https://github.com/umbraco/Umbraco.AI/commit/ca53dd0403e8f46dc4cc2e388878ac20c66dcb66))
* **speechtotext:** Detect off-screen elements via bounding rect ([1e4ef2d](https://github.com/umbraco/Umbraco.AI/commit/1e4ef2dfb20e8f3025fa920bb4d80aee3153faba))
* **speechtotext:** Restore disconnectedCallback to cancel recording on DOM removal ([6c9baf6](https://github.com/umbraco/Umbraco.AI/commit/6c9baf65c3fa090618b900dc8433412fdadf8f29))
* **speechtotext:** Skip initial IntersectionObserver callback ([8f7a777](https://github.com/umbraco/Umbraco.AI/commit/8f7a77762b4b87d5f5c073152f64dae1bbde4882))
* **speechtotext:** Use checkVisibility() instead of IntersectionObserver ([81b1666](https://github.com/umbraco/Umbraco.AI/commit/81b1666c0032dddbc2bae4f07af918b63c3ee201))

## [1.7.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.6.0...Umbraco.AI@1.7.0) (2026-03-26)

### feat

* **core,agent:** Add alias-based WithProfile and WithGuardrails to inline builders ([ff75a6d](https://github.com/umbraco/Umbraco.AI/commit/ff75a6db612e7dc153824a0764fccd7ee9e2db23))
* **core,agent:** Add ChatOptions override support for inline executions ([abf7557](https://github.com/umbraco/Umbraco.AI/commit/abf75570cebe641f01e02fbeb04f13941551fcde))
* **core:** Add AsPassThrough to inline chat builder ([f8e90d0](https://github.com/umbraco/Umbraco.AI/commit/f8e90d0dcbde1c90158039f99995a3e5b3fc5bf2))
* **core:** Add element type support to PropertyValueFormatter ([1b1788e](https://github.com/umbraco/Umbraco.AI/commit/1b1788efadb90565b023828be396c26edb58bb6f))
* **core:** Add get_content_by_route tool using IDocumentUrlService ([d7abbef](https://github.com/umbraco/Umbraco.AI/commit/d7abbef2d62805c05069ee6f59a74e257727ff5f))
* **core:** Add inline chat builder with notifications and telemetry ([95cd1a8](https://github.com/umbraco/Umbraco.AI/commit/95cd1a87100f4c348ba88c398c94d7eeb63e8f5e))
* **core:** Add read tools for copilot content access ([1473b3b](https://github.com/umbraco/Umbraco.AI/commit/1473b3b68d75713ebf4e961c7ac2f9994b95f97f))
* **core:** Improve search relevance with field boosting and phrase matching ([d8880ba](https://github.com/umbraco/Umbraco.AI/commit/d8880ba1c6b70500364086d9090157ae9a6f4138))
* **search,core:** Add Umbraco.AI.Search semantic vector search package ([dfffb84](https://github.com/umbraco/Umbraco.AI/commit/dfffb848d41449639a965da8cfde833c8c426b50))

### fix

* **core:** Distinguish IPublishedContent from IPublishedElement in formatter ([9b4bf60](https://github.com/umbraco/Umbraco.AI/commit/9b4bf600268186164176f0b78f221cb0b136d7c7))
* **core:** Filter search results by user start node permissions ([7881163](https://github.com/umbraco/Umbraco.AI/commit/788116398a1060b82e8b0eed201c2ad32ddf793c))
* **core:** Reuse existing runtime context scope in inline chat API ([6c021f4](https://github.com/umbraco/Umbraco.AI/commit/6c021f4984da3e9e7cea9760aba26d8f750e111b))

## [1.6.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.5.0...Umbraco.AI@1.6.0) (2026-03-16)

### feat

* **core,agent,agent-deploy:** Generalize guardrail evaluators and promote GuardrailIds to agent level ([8371869](https://github.com/umbraco/Umbraco.AI/commit/8371869be6d3d84d8f2451f111d7086dc07e4aa9))
* **core,agent:** Add classifier chat profile setting for agent routing ([c416145](https://github.com/umbraco/Umbraco.AI/commit/c41614519de91374fcb84a26f1dea269825c17e4))
* **core,deploy:** Add guardrail Deploy support across all Deploy projects ([0527502](https://github.com/umbraco/Umbraco.AI/commit/052750206e2cecf613c686688c6d879edfd4fcf3))
* **core,deploy:** Add guardrail persistence, notifications, versioning, and tests ([c08f9ff](https://github.com/umbraco/Umbraco.AI/commit/c08f9ffd6eb6b5ec77e7e09d214d4cef40857326))
* **core,prompt,agent:** Add Governance tab to profile, prompt, and agent workspaces ([9983fdd](https://github.com/umbraco/Umbraco.AI/commit/9983fddf3f06b796230f263774ad25660d71307a))
* **core,prompt,agent:** Add guardrail integrations for Prompt, Agent, and Tests ([b3a9b04](https://github.com/umbraco/Umbraco.AI/commit/b3a9b045d5d2e33d2da3de5bc2bf4843911d15c1))
* **core,prompt,agent:** Show guardrail name in evaluation results and support delete by alias ([ff4cf0b](https://github.com/umbraco/Umbraco.AI/commit/ff4cf0bcab19e2ebd949080023b3e741dbd9c0c3))
* **core:** Add Blocked status for guardrail-blocked audit logs ([40d1032](https://github.com/umbraco/Umbraco.AI/commit/40d1032d71ddb132f81b909eed27802616ec2f27))
* **core:** Add guardrail test grader ([43e455d](https://github.com/umbraco/Umbraco.AI/commit/43e455dc187c8eeca3d35ae31676c2dfdb90c433))
* **core:** Add OpenTelemetry tracing and metrics support ([37a8164](https://github.com/umbraco/Umbraco.AI/commit/37a81641a25692313ed3b4248a282179e2221c99))
* **core:** Add Redact action and IAIGuardrailRedactable interface for guardrail evaluators ([86d5e11](https://github.com/umbraco/Umbraco.AI/commit/86d5e1125ec5bcb0817aae80ce25cc64101419b5))
* **core:** Add response guardrails system for AI safety enforcement ([bdcffc4](https://github.com/umbraco/Umbraco.AI/commit/bdcffc4e2fe4bf8d4db72f879bb1bb12f082a3ae))
* **core:** Implement redaction logic in guardrail chat client middleware ([afafa97](https://github.com/umbraco/Umbraco.AI/commit/afafa97fde53169fa161c20cfdb2ae3c3f061584))
* **core:** Log warning when guardrail rules flag content ([5452bf6](https://github.com/umbraco/Umbraco.AI/commit/5452bf65856e350b57a573ec1e85792cc5305030))
* **frontend:** Add guardrails UI feature with CRUD, rules editor, and profile integration ([04f573e](https://github.com/umbraco/Umbraco.AI/commit/04f573e30ce74082f5535e41658ee1b885ae9004))
* **ui:** Add Redact option to guardrail rule configuration UI ([db7ae70](https://github.com/umbraco/Umbraco.AI/commit/db7ae704b923a348356651b29927062446f6061d))

### fix

* **core,agent,prompt:** Fix SQLite migration NullReferenceException in Development mode ([44306b9](https://github.com/umbraco/Umbraco.AI/commit/44306b9abc7bbe1846c7b3e5a88d2487f2b9c549))
* **core,prompt,agent,copilot:** Add white-space nowrap to all uui-tag elements ([e4e9c04](https://github.com/umbraco/Umbraco.AI/commit/e4e9c04e3cbe7eb1c8782c20915032081d421f55))
* **core,prompt,agent:** Fix UI labels, noResults localization key, and regenerate API clients ([dde99b2](https://github.com/umbraco/Umbraco.AI/commit/dde99b2770c675afc8b7979a3b737f06558bdaee))

### refactor

* **core,agent,prompt:** Move ConfigureDatabaseProvider to DbContext classes ([6f086dd](https://github.com/umbraco/Umbraco.AI/commit/6f086dd17b4aedb9be0f7594e0fe40aa50ca03d8))
* **core,agent,prompt:** Remove redundant DataDirectory resolution from migration handlers ([b089bf1](https://github.com/umbraco/Umbraco.AI/commit/b089bf1b7e8da0eeaf9b2904c9cf2ca656342324))
* **core,agent,prompt:** Simplify migration handler fix and correct root cause diagnosis ([c2dc3ec](https://github.com/umbraco/Umbraco.AI/commit/c2dc3ec43f99911a61e9e3737427e5ad6ffc62b7))
* **core:** Extract shared Activity enrichment into AIActivityEnricher ([af5a90b](https://github.com/umbraco/Umbraco.AI/commit/af5a90bee2cec37866eba4dc0104a214f6c825ee))
* **core:** Remove Enabled flag from AIGuardrailRule ([3e633c2](https://github.com/umbraco/Umbraco.AI/commit/3e633c2613bc6df29a0ba4308fde366ecc1c80de))
* **core:** Rename IAIGuardrailRedactable to IAIRedactableGuardrail ([6f32635](https://github.com/umbraco/Umbraco.AI/commit/6f32635f45f42bf1fddc3be5d0a2666d815a48f1))
* **core:** Rename IAIRedactableGuardrail to IAIRedactableGuardrailEvaluator ([b2a8b4f](https://github.com/umbraco/Umbraco.AI/commit/b2a8b4f24f50411fb4a10b4a095b1018edbde989))
* **core:** Rename RedactableMatch to RedactionCandidate ([93daddb](https://github.com/umbraco/Umbraco.AI/commit/93daddb6c295134359f44f1dbfbe00f178ba0f37))
* **frontend:** Replace hand-written guardrail API with generated SDK service ([57a0dde](https://github.com/umbraco/Umbraco.AI/commit/57a0dde1359d85174962b1eeb49c4bbec670b725))
* **ui:** Reorder settings to show Classifier Chat Profile before Default Embedding Profile ([0037408](https://github.com/umbraco/Umbraco.AI/commit/00374082c243a4f2fef792c4af16115134b63180))
* **ui:** Reorganize section sidebar into Configuration and Monitoring groups ([e7a4169](https://github.com/umbraco/Umbraco.AI/commit/e7a41697e66b53cc314c814dc37c61978c91b311))

## [1.5.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.4.1...Umbraco.AI@1.5.0) (2026-03-12)

### feat

* **core:** Add block entity adapter for Block List/Grid support (#87) ([58c2e71](https://github.com/umbraco/Umbraco.AI/commit/58c2e71e258dd1eeb8ca16932956db357ad27736)), closes [#87](https://github.com/umbraco/Umbraco.AI/issues/87) [#38](https://github.com/umbraco/Umbraco.AI/issues/38)
* **api:** Add remaining test run and discovery endpoints ([b3bac67](https://github.com/umbraco/Umbraco.AI/commit/b3bac671ba2893be8d0499903f1ae0b1f63e11e3))
* **api:** Add Test Management API foundation ([abdf178](https://github.com/umbraco/Umbraco.AI/commit/abdf178ff17a045d8312fdb1119f59bbf5f2a404))
* **api:** Add test run management API endpoints ([19279c5](https://github.com/umbraco/Umbraco.AI/commit/19279c5551e7b60899ddba19ee475fc564054403))
* **api:** Complete Test Management API implementation ([4d11217](https://github.com/umbraco/Umbraco.AI/commit/4d11217fe8e8547cbdb4b97de1166a9bb897507c))
* **core,frontend:** Add baseline setting and comparison UI for test runs ([18ba901](https://github.com/umbraco/Umbraco.AI/commit/18ba901ef9d9463f3acf9126cd245fb93d4a5c49))
* **core,frontend:** Add IsBaseline to run API and fix baseline action in global view ([ff8b4a7](https://github.com/umbraco/Umbraco.AI/commit/ff8b4a7207fdf8db277365d8755a2b92e5105686))
* **core,frontend:** Add mock entity editor extension point and CMS editor ([4a6cd9d](https://github.com/umbraco/Umbraco.AI/commit/4a6cd9d1b95478f5fe80a5a33c1afacc0a9c7d98))
* **core,frontend:** Add profile picker property editor and refine graders ([e28253d](https://github.com/umbraco/Umbraco.AI/commit/e28253df0bc2e4b7de0ef1f7dcf3ff65a06ec6d2))
* **core,frontend:** Enrich grader results with name, type, and metadata ([0a93598](https://github.com/umbraco/Umbraco.AI/commit/0a93598b8a1254ed8bf1856fbec044e7198d1cbc))
* **core:** Add AI Testing domain models ([e7f379f](https://github.com/umbraco/Umbraco.AI/commit/e7f379f3cde75b80bc0b318feb7f13d1796e4874))
* **core:** Add AI Testing persistence layer ([6cce34c](https://github.com/umbraco/Umbraco.AI/commit/6cce34c8683c91220e40a2b2d9ec54f2f80c0cae))
* **core:** Add AI Testing pluggability infrastructure ([77204f3](https://github.com/umbraco/Umbraco.AI/commit/77204f3fb097b040aba75226a429d222911a940a))
* **core:** Add autoSubmit option to item picker modal ([0dc09ac](https://github.com/umbraco/Umbraco.AI/commit/0dc09ac8ce8de26bd44ae62586466eac9cb5b0fd))
* **core:** Add batch execution endpoints for tests ([a95dc96](https://github.com/umbraco/Umbraco.AI/commit/a95dc965f28e5fbdca002e6ea0121601f2570591))
* **core:** Add built-in test graders for AI Testing ([bd146f7](https://github.com/umbraco/Umbraco.AI/commit/bd146f7ea8347d5d89198251889ac01fc0fbc987))
* **core:** Add collection and bulk actions for tests ([cfef40b](https://github.com/umbraco/Umbraco.AI/commit/cfef40bc4376b795f705021f6738e36dad915542))
* **core:** Add entity versioning support for AITest ([f6a19d7](https://github.com/umbraco/Umbraco.AI/commit/f6a19d75f86e4f7d2976df9e01ee1c0000882413))
* **core:** Add entity-types and sub-types API for test mock editing ([3d18c30](https://github.com/umbraco/Umbraco.AI/commit/3d18c30371d2ca321baf484a88b14aeb94dd98a0))
* **core:** Add execution and variation comparison API endpoints ([8c37bb4](https://github.com/umbraco/Umbraco.AI/commit/8c37bb46df1e1f7765a48ad5a81f21e7074d1c39))
* **core:** Add mock entity context support for test features ([f31038a](https://github.com/umbraco/Umbraco.AI/commit/f31038a3263122a116f84dd7a9a2989a49606d5e))
* **core:** Add reusable grader config builder component ([6b52e49](https://github.com/umbraco/Umbraco.AI/commit/6b52e49a61660a7481130e0aaa27f3395c87d03d))
* **core:** Add test feature entity picker infrastructure ([26e3273](https://github.com/umbraco/Umbraco.AI/commit/26e327371e0b45d4b5330121a131e894eb7ba5b4))
* **core:** Add test framework database migrations ([84438ef](https://github.com/umbraco/Umbraco.AI/commit/84438ef172ffc2b6447375bfe50228dc68b33c41))
* **core:** Add test navigation system and workspace infrastructure ([dedc668](https://github.com/umbraco/Umbraco.AI/commit/dedc6680e942591c954bba91e3952efef7cea02d))
* **core:** Add test run service for run management and comparison ([41da0b9](https://github.com/umbraco/Umbraco.AI/commit/41da0b9780643665ed62f3a020e956a0f0740202))
* **core:** Add test run transcript API and tabbed detail modal ([abbfc25](https://github.com/umbraco/Umbraco.AI/commit/abbfc2521336ae63dab83bd0c1ddc0e8fc72ca60))
* **core:** Add test service layer for AI Testing ([ef85cc4](https://github.com/umbraco/Umbraco.AI/commit/ef85cc4569646a6d8300aaa293b1e9c1b01faf27))
* **core:** Add test variation domain models ([1934767](https://github.com/umbraco/Umbraco.AI/commit/19347671b2eb576c6cad9f78e27977cc72bc819a))
* **core:** Add test variation persistence, API models, and migrations ([cddb5dd](https://github.com/umbraco/Umbraco.AI/commit/cddb5ddfb0e855e828f5a4e7c0d3e3ec560127e6))
* **core:** Add variation-aware test execution and result aggregation ([3771c1e](https://github.com/umbraco/Umbraco.AI/commit/3771c1e6dde0441a304be2fb20df311f96abf25e))
* **core:** Implement multi-run execution with pass@k metrics ([acc9894](https://github.com/umbraco/Umbraco.AI/commit/acc9894a8feebb0c03f927d6612e52c015c24dfe))
* **core:** Improve test case editor layout and organization ([3a8ad81](https://github.com/umbraco/Umbraco.AI/commit/3a8ad8197a8cbf892d4583f3d72a055d13a98f3b))
* **core:** Integrate test feature entity picker into test workspace ([678f7fa](https://github.com/umbraco/Umbraco.AI/commit/678f7facd19cf92aa76806e12959bd233ed26193))
* **core:** Keep grader picker open when editing config ([4251ba4](https://github.com/umbraco/Umbraco.AI/commit/4251ba494188039a03e7d0b46401365058f75197))
* **core:** Make TestFeatureId init-only on AITest with UI feature selection ([61af760](https://github.com/umbraco/Umbraco.AI/commit/61af76064ed675117263ad39a5537235ab41906f))
* **core:** Use model editor with schema for test case configuration ([17fc0e5](https://github.com/umbraco/Umbraco.AI/commit/17fc0e5475c43b29fd2f1ee88fc056981936b3b4))
* **frontend,prompt:** Add entity picker and entity property picker editors ([1a78156](https://github.com/umbraco/Umbraco.AI/commit/1a78156823a4292243994aaf8904d234876c80ff))
* **frontend:** Add AI Tests workspace UI components ([bca84a6](https://github.com/umbraco/Umbraco.AI/commit/bca84a6e07aa9faddf7d78724ca6eb2f24b9c61c))
* **frontend:** Add delete entity action to test run collection rows ([27e5e58](https://github.com/umbraco/Umbraco.AI/commit/27e5e5852036b5e16c5da94adeea7e96dc686d6e))
* **frontend:** Add execution grouping to test run table ([a619da0](https://github.com/umbraco/Umbraco.AI/commit/a619da045abb98172faf4404302c8aa36ff94fc9))
* **frontend:** Add execution summary modal with metrics comparison ([1698d80](https://github.com/umbraco/Umbraco.AI/commit/1698d80152a2ef99d79e8b394a5c16380c451703))
* **frontend:** Add Info workspace view to test entity ([4b9cc57](https://github.com/umbraco/Umbraco.AI/commit/4b9cc57f44c5aaee1b796e6ceccba0ee078aa15f))
* **frontend:** Add JSON editor button to mock entity summary card ([5279fb0](https://github.com/umbraco/Umbraco.AI/commit/5279fb0d12571bb6c56d35299481b6aa25d7061c))
* **frontend:** Add run button to test workspace editor ([ceebd11](https://github.com/umbraco/Umbraco.AI/commit/ceebd11e8940531f7a3126dffbd8adeafbf24a8d))
* **frontend:** Add search filter to test runs collection view ([30a503d](https://github.com/umbraco/Umbraco.AI/commit/30a503d6e9ea0a9690a68f45d2cdc348dc00d4ad))
* **frontend:** Add test run UI infrastructure ([5e77c61](https://github.com/umbraco/Umbraco.AI/commit/5e77c61e87d85f6cc7eb41bb0dc8f46c88e738d7))
* **frontend:** Add test variations UI with configuration tab and variation builder ([f549303](https://github.com/umbraco/Umbraco.AI/commit/f549303e4fb31a694761217c9ce356d38e118179))
* **frontend:** Add TestEntityContext composite property editor ([5a626b2](https://github.com/umbraco/Umbraco.AI/commit/5a626b2bdcc9764da8ca526fc7df8a864304cfa9))
* **frontend:** Add View Details entity action for test runs ([09d7e11](https://github.com/umbraco/Umbraco.AI/commit/09d7e11914d8e39cde7530cf4bfd0031dfb9f3cb))
* **frontend:** Display Pass@K scores in test run views ([c7ae06e](https://github.com/umbraco/Umbraco.AI/commit/c7ae06efc79e6d620d04f17f27a772ecaf552bbf))
* **frontend:** Show best variation indicator in execution summary ([206e320](https://github.com/umbraco/Umbraco.AI/commit/206e320b0245b97a106230f0dee9e4c7459b4c34))
* TipTap AI prompt integration with selection support (#86) ([e0c3f24](https://github.com/umbraco/Umbraco.AI/commit/e0c3f24f9f9d95497a3d71c61ecc7f8b59e08453)), closes [#86](https://github.com/umbraco/Umbraco.AI/issues/86)

### fix

* **core,agent:** Resolve build errors after dev merge ([75ff4c1](https://github.com/umbraco/Umbraco.AI/commit/75ff4c1e33b0e9cc844aa643613adc975c27b6ae))
* **core,deploy-prompt,deploy-agent:** Fix failing unit tests ([a0efc8b](https://github.com/umbraco/Umbraco.AI/commit/a0efc8b9c2d12d2021a022050f097e254f97bf3e))
* **core,frontend:** Add baselineRunId to test run response for comparison panel ([0084795](https://github.com/umbraco/Umbraco.AI/commit/0084795af05719d046aba8ba80bbd986565f43f6))
* **core,frontend:** Update frontend for strong type API changes ([0d38b75](https://github.com/umbraco/Umbraco.AI/commit/0d38b752c6fdbe0bfb1b7e66bf96d4d58b40bbf5))
* **core,openai,anthropic,google,microsoft-foundry:** Fix graders and update provider packages ([087a132](https://github.com/umbraco/Umbraco.AI/commit/087a1327d18412e64502c0ac780a8b4b2343cbec))
* **core,prompt,agent:** Fix test feature config deserialization and transcript accuracy ([a0205c4](https://github.com/umbraco/Umbraco.AI/commit/a0205c4e9e0631e3857f6168e4318514fc947228))
* **core,prompt,agent:** Fix test feature repository matching ([6481cbf](https://github.com/umbraco/Umbraco.AI/commit/6481cbf6ca689465aaf58b924403932ede9d3258))
* **core:** Add createScaffold method to test detail repository ([da0d37d](https://github.com/umbraco/Umbraco.AI/commit/da0d37d6279b81db1c13e19d9a4776ea56ee378f))
* **core:** Add null checks for modal manager in grader config builder ([8ea1dfd](https://github.com/umbraco/Umbraco.AI/commit/8ea1dfd0959bb1a497e7bc5339a897b3f9d197f5))
* **core:** Correct test workspace context token definition ([9a4e00a](https://github.com/umbraco/Umbraco.AI/commit/9a4e00a93e937bec53739bd715908f1ee593c1fd))
* **core:** Fix build errors from formatter-to-adapter migration ([73530af](https://github.com/umbraco/Umbraco.AI/commit/73530af9508465624fe708e290be887359dc87c0))
* **core:** Fix compilation errors after dev merge ([6767856](https://github.com/umbraco/Umbraco.AI/commit/6767856dece406c1e5fc7a102b4d8c82a5c657a7))
* **core:** Fix frontend TypeScript errors and template issues ([dab37de](https://github.com/umbraco/Umbraco.AI/commit/dab37de2c82d7c3ea5ed55756cc8e0c95212dcf8))
* **core:** Fix test feature mapper type resolution ([20edae9](https://github.com/umbraco/Umbraco.AI/commit/20edae94ba3ca32ca08a5519a7c5ca04c70d25b5))
* **core:** Merge composition containers and match blueprint layout ([6ac1fa6](https://github.com/umbraco/Umbraco.AI/commit/6ac1fa6fcc4f94bcd660b51a2737542c6fd5cdb1))
* **core:** Persist test transcript to database during test execution ([9c6634c](https://github.com/umbraco/Umbraco.AI/commit/9c6634c95ce10cfc705cf39cb1e34bd1c9771b86))
* **core:** Register test framework repository implementations ([4d30092](https://github.com/umbraco/Umbraco.AI/commit/4d30092214288a6b87d52099b2b21300ea8f7708))
* **core:** Register TestMapDefinition with Umbraco mapper ([3372e1a](https://github.com/umbraco/Umbraco.AI/commit/3372e1a55202b9e893d7308fabbf6061e3c17350))
* **core:** Remove editor element from workspace view manifests ([532b968](https://github.com/umbraco/Umbraco.AI/commit/532b9688a6b541d952259770d0e04d37171ad18e))
* **core:** Remove unused imports from test workspace editor ([a7d4025](https://github.com/umbraco/Umbraco.AI/commit/a7d4025a097d6d5fe43cc211e0e1c0645c29afe3))
* **core:** Resolve grader names from test config in run comparison ([72e2a87](https://github.com/umbraco/Umbraco.AI/commit/72e2a873f5d444d2fda9d3589ad7661757fe6e66))
* **core:** Set all required properties in UpdateTestRequestModel mapper factory ([d5daec1](https://github.com/umbraco/Umbraco.AI/commit/d5daec1482be2af224e850dc524283e362013820))
* **core:** Update all graders to use new AIField API ([6e7b58b](https://github.com/umbraco/Umbraco.AI/commit/6e7b58b596a87dd0a9b1738770cecfa93994da08))
* **core:** Use detail repository with observable pattern for test workspace ([c25c22f](https://github.com/umbraco/Umbraco.AI/commit/c25c22f5294e81c81c4701fb0c86e078f55d6138))
* **core:** Use explicit source type in mapper call ([e22649a](https://github.com/umbraco/Umbraco.AI/commit/e22649a12f0392e907af9f2b1301e833b088cfd1))
* **frontend:** Add clickable link on run text to open detail modal ([96dfe7e](https://github.com/umbraco/Umbraco.AI/commit/96dfe7e8a6d1bf4ecde34db1a8dc097c27805e5a))
* **frontend:** Add context picker to configuration tab and variation editor ([ff8017f](https://github.com/umbraco/Umbraco.AI/commit/ff8017f8cdfe5852f71cceacbb0036d44ff0b938))
* **frontend:** Add placeholder option to entity type picker ([db61704](https://github.com/umbraco/Umbraco.AI/commit/db61704230b0aab78aca11319fec6f18a2577250))
* **frontend:** Fix execution summary modal layout ([b60bcaa](https://github.com/umbraco/Umbraco.AI/commit/b60bcaa01c461c70609f80f43b95dc96b85a7380))
* **frontend:** Fix modal header and tab container overflow ([b2fac97](https://github.com/umbraco/Umbraco.AI/commit/b2fac97f4f1e704d7125c2c02a2e852ee79fab74))
* **frontend:** Fix model editor change handler in grader config ([1912e68](https://github.com/umbraco/Umbraco.AI/commit/1912e68709ea7079e8d9508cac187a2e59d1bcde))
* **frontend:** Fix sub-types not showing on initial load ([90bdb54](https://github.com/umbraco/Umbraco.AI/commit/90bdb54242cd9cf16c3ccd9801cdbd3f27698277))
* **frontend:** Fix sub-types not showing on initial load ([b7ffe72](https://github.com/umbraco/Umbraco.AI/commit/b7ffe72ca3fb07a24887699b294e46362d0cc56c))
* **frontend:** Fix uui-select usage and use uui-toggle for negate ([d1e4e64](https://github.com/umbraco/Umbraco.AI/commit/d1e4e6470f3e20b9275a8370617dfb44e0120143))
* **frontend:** Hide mock entity editor until selections are complete ([19cb83a](https://github.com/umbraco/Umbraco.AI/commit/19cb83a3744757043368a4c4a4b5b6aba95ce1fa))
* **frontend:** Improve grader summary to avoid name duplication ([9bf29d3](https://github.com/umbraco/Umbraco.AI/commit/9bf29d37bee13912b6b66e4754024158a67dde70))
* **frontend:** Keep grader type picker open when config editor is shown ([3aae25a](https://github.com/umbraco/Umbraco.AI/commit/3aae25ab7076e2a0e27d2428b35f5a37e2a02066))
* **frontend:** Move editor header into sticky area matching blueprint ([a2321a9](https://github.com/umbraco/Umbraco.AI/commit/a2321a96c9224eff8581b6d34b129482b829fee1))
* **frontend:** Polish test run table column order and detail modal ([38bff4c](https://github.com/umbraco/Umbraco.AI/commit/38bff4c8ae311392f87c5df8071d2d89335af0f3))
* **frontend:** Rebuild table items when baselineRunId changes ([219c891](https://github.com/umbraco/Umbraco.AI/commit/219c891b97b3db2f842ccd0aece129b4d62478cf))
* **frontend:** Refine execution column in test run table ([2fcc95c](https://github.com/umbraco/Umbraco.AI/commit/2fcc95cb33faf83255a276f04d90391c97569a7d))
* **frontend:** Refresh test run collection after test execution ([f6b0c20](https://github.com/umbraco/Umbraco.AI/commit/f6b0c20562e8fd856bc680bdc20d31568ef61b99))
* **frontend:** Remove border-radius from transcript message styling ([3ab0168](https://github.com/umbraco/Umbraco.AI/commit/3ab0168f2331ea0b78289453ceb24d25fb85b0c2))
* **frontend:** Restore default uui-box padding in execution summary ([aacdcbd](https://github.com/umbraco/Umbraco.AI/commit/aacdcbd52adce17b45a58c27a2ccfd3b47993eb1))
* **frontend:** Show full test ID in test run table view ([f26faa1](https://github.com/umbraco/Umbraco.AI/commit/f26faa116c29d1e2ea848fa81c440e47763ca8ed))
* **frontend:** Show trophy for all tied best variations ([485bc1f](https://github.com/umbraco/Umbraco.AI/commit/485bc1f03cd52740e36a539a57b2bf18a37a89ad))
* **frontend:** Show underline on run detail link ([42b8181](https://github.com/umbraco/Umbraco.AI/commit/42b818146dde0f20a2380a4318a2ae5c60cdf0e8))
* **frontend:** Simplify bulk delete confirm and refresh collection after delete ([79a1718](https://github.com/umbraco/Umbraco.AI/commit/79a1718dd218562b2c2cddb1fd73fc8a127eb959))
* **frontend:** Stop event propagation on run detail link click ([d4c3cfb](https://github.com/umbraco/Umbraco.AI/commit/d4c3cfb2bb06ee5062027c8f49b9e4f0bea2583b))
* **frontend:** Update test workspace Settings view configuration ([962a60e](https://github.com/umbraco/Umbraco.AI/commit/962a60e32a935efefa4d3a232d3e0be0e8ed036b))
* **frontend:** Use clickable Run ID link for run detail modal ([a7c636f](https://github.com/umbraco/Umbraco.AI/commit/a7c636fc1ceb56c40982b5dcc491a792b26b5841))
* **frontend:** Use generated SDK for entity-types API calls ([3ce31fb](https://github.com/umbraco/Umbraco.AI/commit/3ce31fb37fbdebc7559a7281b8ece000e3b95476))
* **frontend:** Use inline styles for table cell content ([29bdbac](https://github.com/umbraco/Umbraco.AI/commit/29bdbacd24a90f25cf3af2db8bf425a6cd1f10ba))
* **frontend:** Use partial update instead of full reload for set baseline action ([90d790e](https://github.com/umbraco/Umbraco.AI/commit/90d790e466167919ed0fb1f28e9b8d54a03f86bb))
* **frontend:** Use SDK TestsService for execution result endpoint ([93305db](https://github.com/umbraco/Umbraco.AI/commit/93305dbc1c7a1ceec6ff681204185c076b05810f))
* **frontend:** Use uui-box for test run detail sections ([838bbfb](https://github.com/umbraco/Umbraco.AI/commit/838bbfbf2478994477f3c99ed9af34d7b3024bec))

### perf

* **core:** Optimize test run service queries for better database performance ([68896ef](https://github.com/umbraco/Umbraco.AI/commit/68896ef33025e5dc8910c8cccadc90558aacebdc))

### refactor

* **core,agent,prompt:** Standardize pagination to use tuples ([a9eb52c](https://github.com/umbraco/Umbraco.AI/commit/a9eb52ca613a4ef0ecc6dd3cbede50f3ac53706d))
* **core,agent,prompt:** Use JsonElement for test case data ([dd5c2f0](https://github.com/umbraco/Umbraco.AI/commit/dd5c2f02be1c024bc1ad804c348edf080c47dcac))
* **core,api,frontend:** Migrate tests to unified AI section ([b801b02](https://github.com/umbraco/Umbraco.AI/commit/b801b02d805dff184cf1ebba0f7bdfc26907b010))
* **core,frontend:** Rename TestCase to TestFeatureConfig and integrate serializer ([67b1412](https://github.com/umbraco/Umbraco.AI/commit/67b14122d4fad7389e8447ce5eb41e37166c80c5))
* **core,prompt,agent:** Remove AITestCase wrapper class ([b0bbd33](https://github.com/umbraco/Umbraco.AI/commit/b0bbd33350d1aa24aac17d25c507beed292ec915))
* **core,prompt,agent:** Use strong types and consistent JSON serializer options ([e26d786](https://github.com/umbraco/Umbraco.AI/commit/e26d786a023862bdfca899bf7bc31374c2b1f63c))
* **core:** Align test framework with Profile/Connection patterns ([f9d28b8](https://github.com/umbraco/Umbraco.AI/commit/f9d28b8f21250d6ab12040b1883aaa142ca655c3))
* **core:** Align test workspace with connections workspace patterns ([832436c](https://github.com/umbraco/Umbraco.AI/commit/832436c73cf4425851cf2829eff9dbac88cf8b7e))
* **core:** Complete rewrite of test workspace editor to follow Umbraco patterns ([53e1c84](https://github.com/umbraco/Umbraco.AI/commit/53e1c849341fc0893d5bb910ff5c1b7434d22449))
* **core:** Decouple AIEditableModelResolver from AIProviderCollection ([17c9a40](https://github.com/umbraco/Umbraco.AI/commit/17c9a40cbb3742162b88958eeabe5af48bb9393b))
* **core:** Migrate test workspace to collection pattern ([6f590a4](https://github.com/umbraco/Umbraco.AI/commit/6f590a4e69cec725a1f4811f5a23475e814b65b8))
* **core:** Move graders to new scoring view ([6487000](https://github.com/umbraco/Umbraco.AI/commit/64870006b53a0696460a9e07e588c43afe1f8f55))
* **core:** Move picker to subdirectory for better organization ([b4a5bf0](https://github.com/umbraco/Umbraco.AI/commit/b4a5bf0f56220ac834153ad631f606a0804663ef))
* **core:** Move test tag management to info view ([eab419f](https://github.com/umbraco/Umbraco.AI/commit/eab419f18d9ed799392120e2156018f31357ad0e))
* **core:** Remove ContextIds from feature config base ([f7df663](https://github.com/umbraco/Umbraco.AI/commit/f7df6638fb9b475f71f62bb6027dc7a5c03ffb6e))
* **core:** Remove final unused repository methods (YAGNI cleanup) ([6ab6355](https://github.com/umbraco/Umbraco.AI/commit/6ab63555f2ad669e63577a0094374576934ed587))
* **core:** Remove manual createScaffold - use base class implementation ([2271461](https://github.com/umbraco/Umbraco.AI/commit/227146144731c80e2d85fa6013f2d2b8829d479c))
* **core:** Remove unused tag filtering methods and fix misleading API ([9ca7bb3](https://github.com/umbraco/Umbraco.AI/commit/9ca7bb35eb3fdaf14d036c2f2b7fa404bdf7c5e7))
* **core:** Rename AITestGrader to AITestGraderConfig ([2104192](https://github.com/umbraco/Umbraco.AI/commit/210419290e951077b2ceb66d50b0ef3f97feb8b4))
* **core:** Replace IAIEntityFormatter with IAIEntityAdapter ([ff10ab0](https://github.com/umbraco/Umbraco.AI/commit/ff10ab0177fa182a8790592845d0c9adc8068a80))
* **core:** Replace manual grader UI with reusable component ([cb81318](https://github.com/umbraco/Umbraco.AI/commit/cb81318689ffba83f843e0c9306045111d3197e3))
* **core:** Rewrite CMS mock entity editor with native property editors ([27769f0](https://github.com/umbraco/Umbraco.AI/commit/27769f014b298e845bc66a9d6f3a67f9d055b8ec))
* **core:** Standardize test terminology from IsEnabled to IsActive ([1b04185](https://github.com/umbraco/Umbraco.AI/commit/1b041858ecd741905899e4de0e5366b0a3900531))
* **core:** Update test collection create action to match connections pattern ([083553d](https://github.com/umbraco/Umbraco.AI/commit/083553d6b7fa87c656a2e366eab5c34139167ca2))
* **core:** Use full TestRun naming in service methods and parameters ([5b709d6](https://github.com/umbraco/Umbraco.AI/commit/5b709d631acba2e3bde4e28b928d32359975a4eb))
* **core:** Use hey-api client for grader API calls ([7d853cd](https://github.com/umbraco/Umbraco.AI/commit/7d853cde6a04cd07da49ec61e57ca4e386332f9f))
* **core:** Use private field for data source access in repository ([7d79c24](https://github.com/umbraco/Umbraco.AI/commit/7d79c24f37e7515c4bff3d7bad231fe4205b19d9))
* **core:** Use UmbracoMapper in UpdateTestController ([c349ee0](https://github.com/umbraco/Umbraco.AI/commit/c349ee0608c205fb47fc128c2a18cab98a3c276a))
* **frontend:** Decompose AITestRepository into specialized repositories ([68ebe4e](https://github.com/umbraco/Umbraco.AI/commit/68ebe4e1fd0eb637635557153b26038a84770f59))
* **frontend:** Delegate run button to entity action ([c6697a8](https://github.com/umbraco/Umbraco.AI/commit/c6697a8555f54d23beec08ff68691b05cb2252f4))
* **frontend:** Extract grader results into standalone components ([a2b0a67](https://github.com/umbraco/Umbraco.AI/commit/a2b0a674ba70e67218fa5d76eaeeb2e097688bcc))
* **frontend:** Extract test entity context into reusable component ([eef745e](https://github.com/umbraco/Umbraco.AI/commit/eef745eabe31417175f7d4618fe0afa6920d43ac))
* **frontend:** Flip execution summary table orientation ([de8b8f6](https://github.com/umbraco/Umbraco.AI/commit/de8b8f6559b47e9017aadab3a6d59741203e3620))
* **frontend:** Move baseline tag to modal header ([a813bbe](https://github.com/umbraco/Umbraco.AI/commit/a813bbe80192271afaa07b5eac54deec3431305a))
* **frontend:** Move test run components to components folder ([720ee3d](https://github.com/umbraco/Umbraco.AI/commit/720ee3d22c70e80f3f4b37b764ca514673fd414a))
* **frontend:** Remove debugger statements from test entity ([bba295a](https://github.com/umbraco/Umbraco.AI/commit/bba295a59ba03faa8818445021849f670443fe76))
* **frontend:** Rename variation components with test- prefix and ([87a9a8b](https://github.com/umbraco/Umbraco.AI/commit/87a9a8b589239362d67f5614432670af50059f70))
* **frontend:** Simplify test run table columns ([ec80ae3](https://github.com/umbraco/Umbraco.AI/commit/ec80ae3665980d67d04b5274c928114f3f0a2a59))
* **frontend:** Unify comparison summary into single panel ([15d7c72](https://github.com/umbraco/Umbraco.AI/commit/15d7c7202e8366ee780e0e344bea8a99f56103a9))
* **frontend:** Use trophy icon column for best variation ([a586eb9](https://github.com/umbraco/Umbraco.AI/commit/a586eb91af13bbf59cb5de94cc843837dd14ad80))
* **frontend:** Use umb-property-layout in grader config editor ([0c607c5](https://github.com/umbraco/Umbraco.AI/commit/0c607c52c960aa114413a80477bec761b9023fbf))
* **frontend:** Use uui-box for comparison summary and flag icon for baseline ([91bd0fd](https://github.com/umbraco/Umbraco.AI/commit/91bd0fd2559d7ecd3a8d3a3cfa1dfe5167fc9632))

## [1.4.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.4.0...Umbraco.AI@1.4.1) (2026-03-04)

### fix

* **core:** Use simple section alias for endpoint permissions ([bc8ef0b](https://github.com/umbraco/Umbraco.AI/commit/bc8ef0b8a4d8e8dd764a06deb9e1430d8dee59f6))

## [1.4.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.3.0...Umbraco.AI@1.4.0) (2026-03-04)

### feat

* **core:** Make capability client creation async ([5f14ce1](https://github.com/umbraco/Umbraco.AI/commit/5f14ce1893496aac6b314afd56ab0d23f7674cbd))

### fix

* **core:** Prevent ResolveModel from mutating typed settings objects ([7f83734](https://github.com/umbraco/Umbraco.AI/commit/7f83734d6bce74cec4024817fdbd6f12d1d3475a))
* **core:** Use direct DB access for admin group section assignment migration ([eb43f5d](https://github.com/umbraco/Umbraco.AI/commit/eb43f5d76de3e3b49a8154d89b1402dbdcce0a1c))
* **frontend:** Prevent tag text wrapping in context and profile pickers ([fa284e0](https://github.com/umbraco/Umbraco.AI/commit/fa284e0f8b99e4874de72fdfebb3c28d5fa49dd8))

## [1.3.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.2.0...Umbraco.AI@1.3.0) (2026-03-02)

### feat

* **core,deploy:** Add Deploy support for AISettings ([5b16415](https://github.com/umbraco/Umbraco.AI/commit/5b164152cee40ca7a2485a737417148f562c3d5a))
* **core:** Add concrete service connectors and notification handlers for Deploy ([38013de](https://github.com/umbraco/Umbraco.AI/commit/38013dedc350d38f7646c4cfa094a2370253583c))
* **core:** Add migration to grant Admin group access to AI section ([53efdc2](https://github.com/umbraco/Umbraco.AI/commit/53efdc27ef227573cea7307a917dddc27223d2a9))
* **core:** Add profile deletion protection for default settings ([8f93e8d](https://github.com/umbraco/Umbraco.AI/commit/8f93e8dd276efbd074eca06c2900d1aaf8618695))
* **core:** Add Saving and Deleting notifications for AISettings ([f7c210e](https://github.com/umbraco/Umbraco.AI/commit/f7c210e76123e8e4b82cbd1d8b1fce0424877650))
* **core:** Add Umbraco.AI.Deploy project structure and base classes ([0135286](https://github.com/umbraco/Umbraco.AI/commit/0135286a967332c8f9e99df28c45267adc72f447))
* **frontend:** Add entity actions support to container menu items ([11615bc](https://github.com/umbraco/Umbraco.AI/commit/11615bc0db73f437c7979749ed0a84943e26987a))

### fix

* **core,prompt,agent:** Fix compilation errors in Deploy packages ([3efbbb2](https://github.com/umbraco/Umbraco.AI/commit/3efbbb2cd780624419f9e069e5996f10494bd843))
* **core:** Allow connection alias to be updated on save ([130bceb](https://github.com/umbraco/Umbraco.AI/commit/130bcebc9f1cc99d09834289c101a8077cad2121)), closes [#75](https://github.com/umbraco/Umbraco.AI/issues/75)
* **core:** Fix raw string literal interpolation in LLMJudgeGrader ([20ca003](https://github.com/umbraco/Umbraco.AI/commit/20ca003464a614443c1e30059a4ba5fae32d2c68))
* **core:** Handle connection in-use check via AIConnectionDeletingNotification handler ([39dc1e9](https://github.com/umbraco/Umbraco.AI/commit/39dc1e914e3f2c05950e027e61ef10daaf4738f7)), closes [#76](https://github.com/umbraco/Umbraco.AI/issues/76)
* **core:** Prevent picker components from re-fetching on unchanged value ([07bd268](https://github.com/umbraco/Umbraco.AI/commit/07bd26888df6232646abcaac5d4ce6c4bfacca33)), closes [#70](https://github.com/umbraco/Umbraco.AI/issues/70)
* **core:** Reduce analytics aggregation log noise ([453fb42](https://github.com/umbraco/Umbraco.AI/commit/453fb42aca44282fff2d2f7f8af951510de3ea3c)), closes [#68](https://github.com/umbraco/Umbraco.AI/issues/68)
* **core:** Return ProblemDetails response when profile deletion is cancelled ([5e0a695](https://github.com/umbraco/Umbraco.AI/commit/5e0a695da48f8f6aa0bbe99d78fad5307cebe648))
* **core:** Update notification handler to use Umbraco.AI notification pattern ([fda4fd5](https://github.com/umbraco/Umbraco.AI/commit/fda4fd516a4807474ded2717752c728603675372))
* **frontend:** Show error toast notifications on delete failures ([ef6073d](https://github.com/umbraco/Umbraco.AI/commit/ef6073d389e13c6b7ded14b2dd3ce117353a904d))

### refactor

* **core,deploy:** Introduce IAIEntity interface to reduce boilerplate ([7b08de1](https://github.com/umbraco/Umbraco.AI/commit/7b08de15fb3faca38a2137902f6b2b2e263fc987))
* **core,deploy:** Remove deletion notifications for AISettings ([674c893](https://github.com/umbraco/Umbraco.AI/commit/674c89385b2079f9e564f7cc3f05bf579d5b2cdf))
* **core:** Rename ByConnection to WithConnection ([bf64267](https://github.com/umbraco/Umbraco.AI/commit/bf64267c052d10cc44afd38ad3b10e0e7b405a0a))

## [1.2.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.1.0...Umbraco.AI@1.2.0) (2026-02-17)

### ⚠ Breaking change

* **core,agent:** from previous approach: Now distinguishes between context-bound
and cross-context tools based on ForEntityTypes declaration.

**Context-bound tools (filtered by entity type):**
- Backend tools with ForEntityTypes declared (e.g., content-read, media-write)
- Frontend tools with scopes that declare ForEntityTypes
- Only sent to LLM when editing matching entity types

**Cross-context tools (always available):**
- Backend tools without ForEntityTypes (e.g., search, navigation)
- Frontend tools without scopes or with scopes lacking ForEntityTypes
- Always sent to LLM regardless of current context

**Rationale:**
User could be editing a document but ask "show me media" - media tools should
be available. But frontend tools operating on current entity (e.g., set property)
should only appear when editing compatible entity types.

**LLM Context Awareness:**
Runtime context is already injected via AIRuntimeContextInjectingChatMiddleware,
providing entity type, section, user info. LLM uses this to make informed tool
choices without hard filtering cross-context tools.

Updated:
- AIToolContextFilter: Only filters by entity type (removed section filtering)
- AIAgentFactory: Added FilterFrontendToolsByContext for frontend tools
- Comments clarify context-bound vs cross-context distinction

### ⚠ BREAKING CHANGE

* **frontend:** UaiSerializedEntity structure changed for entity adapters

Changes:
- UaiSerializedEntity now has data field instead of contentType and properties
- Mark UaiSerializedProperty as deprecated (kept for reference)
- Update document adapter to nest structure inside data field:
  Before: { entityType, contentType, properties[] }
  After: { entityType, data: { contentType, properties[] } }

Allows third-party adapters to use domain-appropriate JSON structures
instead of being forced into rigid property arrays.
* **core:** AISerializedEntity.Properties replaced with Data field

Changes:
- AISerializedEntity now uses JsonElement Data instead of Properties collection
- Remove ContentType from top level (moved to data field)
- Mark AISerializedProperty as obsolete (kept for reference)
- Refactor AIEntityContextHelper to use formatter collection
- Update SerializedEntityContributor to check for data field
- BuildContextDictionary extracts data from JsonElement structure
- FormatForLlm delegates to entity-type-specific formatters

Adapters must now nest data inside the data field:
Before: { entityType, contentType, properties[] }
After: { entityType, data: { contentType, properties[] } }
* **core,agent:** Backend tools no longer filtered by context

**Section Context:**
- SectionContextContributor now adds system message to inform LLM
- Format: "## Current Section\nThe user is currently in the 'content' section."

**Tool Metadata:**
- AIFunctionFactory enriches tool descriptions with ForEntityTypes metadata
- Example: "Retrieves content documents. [Suitable for entity types: document, documentType]"
- Helps LLM choose appropriate tools based on entity type

**Backend Tool Filtering Removed:**
- Backend tools are NO LONGER filtered by context (cross-context by design)
- LLM uses runtime context (section, entity) + tool metadata to make informed decisions
- Frontend tools STILL filtered (operate on currently open entity)

**How it works:**
1. Runtime context injects section + entity info via system messages
2. Tool descriptions include ForEntityTypes metadata
3. Backend tools always available (LLM decides based on context + metadata)
4. Frontend tools filtered to current entity type only


* hide/show model property depending on loadingModels ([1c68091](https://github.com/umbraco/Umbraco.AI/commit/1c68091778d63a68888c667ec7c4b1ef6e2a232c))
* removing wrapper class from div ([1cf1ece](https://github.com/umbraco/Umbraco.AI/commit/1cf1ece58f3e3974a70f6cd75d5b836a70dfb06d))
* duplicated validation messages fix for model property ([ac0245e](https://github.com/umbraco/Umbraco.AI/commit/ac0245e9ffdf9ac8a340b441df399e5923f791fd))

### feat

* **agent,core:** Register surface context contributor at startup level ([ef7a576](https://github.com/umbraco/Umbraco.AI/commit/ef7a5769f465d479a0de241f29a431a14b8aefc4))
* **core,agent:** Add runtime context-based tool filtering to agent factory ([8f8c5ef](https://github.com/umbraco/Umbraco.AI/commit/8f8c5ef0bb7cd925f4ae9202e890771323296138))
* **core,agent:** Add section context and tool metadata to LLM ([c56e727](https://github.com/umbraco/Umbraco.AI/commit/c56e727fa0113540ef32c9cdab5c591f548605b2))
* **core,copilot:** Add manifest-driven request context contributor system ([ec3f985](https://github.com/umbraco/Umbraco.AI/commit/ec3f98503ed98b96e86f3a6c78f9320922eccb3b))
* **core,frontend:** Add Group property to AIField for visual field grouping ([16ec4bc](https://github.com/umbraco/Umbraco.AI/commit/16ec4bc503a2d5913eadb40b185ef4d597c11acb))
* **core,frontend:** Make model editor default group configurable ([ba16b58](https://github.com/umbraco/Umbraco.AI/commit/ba16b58170883e8e1848386e81cb9bd7e494f73d))
* **core,prompt,agent:** Add persistent menu highlighting for entity containers ([dd9cf3a](https://github.com/umbraco/Umbraco.AI/commit/dd9cf3a6aac91278a8003befc5c7719e4c0e7fd9))
* **core:** Add "Select All" checkbox to tool scope permissions ([0488e63](https://github.com/umbraco/Umbraco.AI/commit/0488e630c6192d0b31cb8adf8fa6db4744337f21))
* **core:** Add AIConnection and AIContext lifecycle notifications ([00176af](https://github.com/umbraco/Umbraco.AI/commit/00176afb445c1feba5b73fbf52f8fe9d6eda39ad))
* **core:** Add AIProfile lifecycle notifications ([7846fd6](https://github.com/umbraco/Umbraco.AI/commit/7846fd69f7253f73ccaf1ef6de1bfc721b5e8a10))
* **core:** Add base notification classes for entity lifecycle events ([e6fb38a](https://github.com/umbraco/Umbraco.AI/commit/e6fb38ad9465263f7c38d204d46de1fd0a80310a))
* **core:** Add entity formatter infrastructure ([3e3a09c](https://github.com/umbraco/Umbraco.AI/commit/3e3a09c5b60e276961c45843809e00a6df0236d5))
* **core:** Add ForEntityTypes to tool scopes for context filtering ([2cb9939](https://github.com/umbraco/Umbraco.AI/commit/2cb993961a97bf952532cabaa0afb77fad477a81))
* **core:** Add group labels for provider settings UI ([9809df5](https://github.com/umbraco/Umbraco.AI/commit/9809df51366c1bd642b6fb37c910306a8a0c4fbf))
* **core:** Add tool counts and empty scope filter to tool scope components ([222db17](https://github.com/umbraco/Umbraco.AI/commit/222db17a80e7af9bc343244a2fd527bf4c1063b8))
* **core:** Add welcome dashboard for AI section ([9a5318b](https://github.com/umbraco/Umbraco.AI/commit/9a5318b9ea3bf0960e86f6906823c97f3cca3bd6))
* **core:** Improve welcome dashboard styling and content ([92c91e2](https://github.com/umbraco/Umbraco.AI/commit/92c91e224fe8839e0ac4637b2e420ebce307fa65))
* **core:** Integrate notification publishing into AIConnection and AIContext services ([3202194](https://github.com/umbraco/Umbraco.AI/commit/3202194b5a5ca941b2d9a70ab98eeb97aea0a447))
* **core:** Integrate notification publishing into AIProfileService ([595deb8](https://github.com/umbraco/Umbraco.AI/commit/595deb81ab2fc891b4bd94a85d959f77d2a7fd4b))
* **core:** Integrate rollback notifications into Core services ([fd157e8](https://github.com/umbraco/Umbraco.AI/commit/fd157e8981c46e132046fcee2de204a82e3bb13e))
* **frontend:** Add tool count tags to scope picker modals ([c9680ef](https://github.com/umbraco/Umbraco.AI/commit/c9680ef5314667c824116e484c0fc98c9f2fef60))
* **frontend:** Localize tool count display using function-based localization ([f8fd5ae](https://github.com/umbraco/Umbraco.AI/commit/f8fd5aeb5621c42f86b746f7da625e70e13e3bda))

### fix

* **core,agent,prompt,copilot:** Add client ready promises to prevent race conditions ([8b961db](https://github.com/umbraco/Umbraco.AI/commit/8b961dbf5c0c8e74198772c6ff44e570238e7c1d))
* **core,agent,prompt:** Migrate authorization to custom AI section ([c5b4503](https://github.com/umbraco/Umbraco.AI/commit/c5b4503031fa5612f636409cc876659e4632fe82))
* **core,agent:** Only filter context-bound tools (those with ForEntityTypes) ([8322ad0](https://github.com/umbraco/Umbraco.AI/commit/8322ad0f3e27a93b91ca295c3cc774f0694fc252))
* **core,prompt,agent:** Use IEventAggregator instead of INotificationPublisher for Umbraco v17 ([0385280](https://github.com/umbraco/Umbraco.AI/commit/03852809bb696a4eaeaf8150f3e30deb6f9377bb))
* **core:** Add IEventAggregator mocks to service unit tests ([30544ec](https://github.com/umbraco/Umbraco.AI/commit/30544ec7f8a215ec51f62ba3a3fb17f01c3fdc16))
* **core:** Add missing IEventAggregator to integration test setup ([312f67f](https://github.com/umbraco/Umbraco.AI/commit/312f67f6b0c6f7ad81500b14928d6dad375ca5d0))
* **core:** Fix AIFunctionFactoryTests to work with sealed AIToolScopeCollection ([6a0aa50](https://github.com/umbraco/Umbraco.AI/commit/6a0aa50fc5d5e63f2fdb187af097c33b850ab08b))
* **core:** Fix compilation errors in entity adapter tests ([8386a24](https://github.com/umbraco/Umbraco.AI/commit/8386a245aced4d8dc6c8a0fb89eddc940e7d9741))
* **core:** Fix entity contributor race condition ([83a99a4](https://github.com/umbraco/Umbraco.AI/commit/83a99a407e79582b43f92a9160ce64432457e62b))
* **core:** Fix race condition causing empty tool scope list ([8585c72](https://github.com/umbraco/Umbraco.AI/commit/8585c72fc30451b21a238bb8ec822a117f1aa803))
* **core:** Fix StatefulNotification constructor and update tests with IEventAggregator ([97eeceb](https://github.com/umbraco/Umbraco.AI/commit/97eeceb1125b05b1fa6d64a631d136735d75121b))
* **core:** Fix timezone detection in timestamp formatter ([0734deb](https://github.com/umbraco/Umbraco.AI/commit/0734deb46b96b7f4778a287ba40f72655f355c96))
* **core:** Fix timezone handling in AI Logs timestamps ([e6bfc33](https://github.com/umbraco/Umbraco.AI/commit/e6bfc33e30cc8f58114a86722c21f846e165ff93)), closes [#49](https://github.com/umbraco/Umbraco.AI/issues/49)
* **core:** Handle JsonElement deserialization in typed tools ([9f2772b](https://github.com/umbraco/Umbraco.AI/commit/9f2772b2fb1fa4e46dd24c4d8bb4b056b7ec5977)), closes [#48](https://github.com/umbraco/Umbraco.AI/issues/48)
* **core:** Skip encryption for configuration references in sensitive fields ([b425567](https://github.com/umbraco/Umbraco.AI/commit/b425567a04146e54ff50c945aa514be6123d0f36))
* **core:** Use correct extension API for frontend tool repository lookup ([2903ac8](https://github.com/umbraco/Umbraco.AI/commit/2903ac852a9538f4317abc7b15e8a16a5b6a998d))
* **core:** Use relative import to avoid circular dependency in tool controller ([dfb03fd](https://github.com/umbraco/Umbraco.AI/commit/dfb03fd240570abf56a271941655759eed593784))

### refactor

* **core,agent-ui,copilot:** Extract surface contributor into reusable kind ([7e2100c](https://github.com/umbraco/Umbraco.AI/commit/7e2100c5c3a69f81b71988378fc6997f4beaa5c5))
* **core,agent-ui,copilot:** Rename surface kind to agentSurface ([c578ef3](https://github.com/umbraco/Umbraco.AI/commit/c578ef3aa9a88f925241b2ea811dc83563d19a5c))
* **core,agent,copilot:** Rename SectionAlias to Section ([353e167](https://github.com/umbraco/Umbraco.AI/commit/353e1670fdcdc09f88c9055d81d7b688b693bccc))
* **core,frontend:** Construct group localization keys by convention ([c1806d0](https://github.com/umbraco/Umbraco.AI/commit/c1806d0816e56903d1a9e754ef5921a5c62e9251))
* **core,frontend:** Move group localization key construction to frontend ([dc9afd5](https://github.com/umbraco/Umbraco.AI/commit/dc9afd57f8534c495776d42dff40b0ac5b74067d))
* **core,prompt:** Rename PropertyChange to ValueChange ([bcc58fd](https://github.com/umbraco/Umbraco.AI/commit/bcc58fdc44178839d78ec4daf7f1a52828827720))
* **core:** Improve version history pagination layout ([22b7272](https://github.com/umbraco/Umbraco.AI/commit/22b7272e3b19760f783f1b9638c9eb63c3e90a9a))
* **core:** Remove documentType and mediaType from built-in scopes ([f0c4f16](https://github.com/umbraco/Umbraco.AI/commit/f0c4f166662835a8186c66b4ede7f339b3d62240))
* **core:** Remove pagination wrapper div and styles ([2360b12](https://github.com/umbraco/Umbraco.AI/commit/2360b1214e2879bbff2b301970324284caf6a20c))
* **core:** Replace custom pagination with uui-pagination component ([814bdb9](https://github.com/umbraco/Umbraco.AI/commit/814bdb90579e4813af71e050a4d660d26be14812))
* **core:** Replace Properties with Data field in AISerializedEntity ([d3edbbb](https://github.com/umbraco/Umbraco.AI/commit/d3edbbbf5a501b491628afb06b7f709a8ff6eb0c))
* **core:** Simplify field group localization key generation ([4f75f27](https://github.com/umbraco/Umbraco.AI/commit/4f75f27eda7871d18720f058705b2d2dc818041c))
* **core:** Update version diff column header from Alias to Name ([2a0eee0](https://github.com/umbraco/Umbraco.AI/commit/2a0eee0853c70cb1791b3d7a77fa275f060f3ffb))
* **core:** Use C# property initializers for field default values ([1687d95](https://github.com/umbraco/Umbraco.AI/commit/1687d9566416ec377cf45af5c3bc6c068b531621))
* **frontend:** Simplify model editor to always group fields ([4ae056e](https://github.com/umbraco/Umbraco.AI/commit/4ae056e6daf5d2b6907458838c8f77418a31c591))
* **frontend:** Update entity adapter types to use data field ([ae1fbdb](https://github.com/umbraco/Umbraco.AI/commit/ae1fbdbd0666ec207a85b5fb90596c8018bb4809))

## [1.1.0](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.0.0...Umbraco.AI@1.1.0) (2026-02-10)

### ⚠ BREAKING CHANGE

* **core:** Removes the DetailLevel setting from audit logs and changes
default persistence behavior.

- Remove AIAuditLogDetailLevel enum (was never checked in code)
- Remove DetailLevel from AIAuditLog model and AIAuditLogEntity
- Remove DetailLevel from API response models
- Change PersistPrompts default from false to true
- Change PersistResponses default from false to true
- Keep PersistFailureDetails default as true
- Create database migrations to drop DetailLevel column (SQL Server & SQLite)
- Update docs to reference PersistPrompts/PersistResponses

The three boolean flags provide clearer, more flexible control than abstract
detail levels. Users can still disable any persistence option in
appsettings.json if needed for privacy.


### feat

* add missing properties to uaiProfile ([701c738](https://github.com/umbraco/Umbraco.AI/commit/701c7383cc26e1fdc7c2d81c7bb17d0797435b54))
* **core,agent,copilot:** Add tool metadata flow for scope and destructive permissions ([6e9efbc](https://github.com/umbraco/Umbraco.AI/commit/6e9efbc5cd01b4fb79ec3731a47e4ca64b05efb7))
* **core,agent,prompt:** Add alias existence API endpoints ([f48d7e9](https://github.com/umbraco/Umbraco.AI/commit/f48d7e9eb8218fee27adbb8bec00ed74c0c897ff))
* **core,agent,prompt:** Add visual error indicators for duplicate alias validation ([cdc56f0](https://github.com/umbraco/Umbraco.AI/commit/cdc56f0ea9f394a6acbbe7e8f43cd12bfbee4a65))
* **core:** Add ConnectionAliasExistsAsync and ProfileAliasExistsAsync methods ([b1d1f95](https://github.com/umbraco/Umbraco.AI/commit/b1d1f95fc835ead5cb69d2f6181c143183eabf7e))
* **core:** Add context alias uniqueness validation backend ([76e85ff](https://github.com/umbraco/Umbraco.AI/commit/76e85ffe8bc9df86a37d5aac67f89955a396c2e3))
* **core:** Add generic user-group-settings-list component ([6978289](https://github.com/umbraco/Umbraco.AI/commit/697828987fbdcabdd355ab19f699a4293d905db1))
* **core:** Add localization entries for built-in tools ([9c69a2a](https://github.com/umbraco/Umbraco.AI/commit/9c69a2a1a73592048bcbcc9ea2fcb4ba7717d0fd))
* **core:** Add localization for get_umbraco_media tool ([41d9647](https://github.com/umbraco/Umbraco.AI/commit/41d96478c4b1f13e4f76c8fa394d95e8f085791e))
* **core:** Add localization support for tool names in picker ([bfb1390](https://github.com/umbraco/Umbraco.AI/commit/bfb1390f6ef03b2f32a6787f183c4d96d9d355d5))
* **core:** Add tool scope API endpoint ([2c2f913](https://github.com/umbraco/Umbraco.AI/commit/2c2f9135a710c0f2ca1c0e6a7affe5c280f4da17))
* **core:** Add validation to Profile workspace ([3f9f3f4](https://github.com/umbraco/Umbraco.AI/commit/3f9f3f4719ddc9604d40da04ac9764c94d86a5fd))
* **core:** Display full scope/tool info in permission override components ([e014db6](https://github.com/umbraco/Umbraco.AI/commit/e014db66b9ae199c8e7a54f5a6f0661fb75436de))
* **core:** Make user group list items clickable to open editor ([0b06162](https://github.com/umbraco/Umbraco.AI/commit/0b06162cdb5a0a1d5f7491e8b03d00e28baa7ee6))
* **core:** Replace text input with tool picker modal in tool permissions override ([02d50ed](https://github.com/umbraco/Umbraco.AI/commit/02d50eda4812d46f94fef11a4b59e04bedb2090a))
* **core:** Update built-in tool scope icons ([8639ba7](https://github.com/umbraco/Umbraco.AI/commit/8639ba72850d7724bb5ebbc323ef9f8f10b8e89a))
* **frontend:** Add validation localization strings ([a5094f9](https://github.com/umbraco/Umbraco.AI/commit/a5094f9bf70064025f6967bf3d2592f74a229925))
* **frontend:** Implement Connection workspace validation ([a4c655d](https://github.com/umbraco/Umbraco.AI/commit/a4c655d3a3e3c3ecb54183b63ba0733fe96950aa))

### fix

* **core,agent,prompt:** Add checkValidity() to trigger visual validation state ([b1dc012](https://github.com/umbraco/Umbraco.AI/commit/b1dc0129791129e28becc7b8ff9165d72e628000))
* **core,agent,prompt:** Escape hyphen in regex pattern ([49092af](https://github.com/umbraco/Umbraco.AI/commit/49092afef2ce95239bbc33cd748df9d5fdb37fbd))
* **core,agent,prompt:** Fix validation blocking by calling checkValidity() method ([1766901](https://github.com/umbraco/Umbraco.AI/commit/1766901e5e308235aed721bdbfc90d84e3c07fd5))
* **core,agent,prompt:** Fix validation issues from code review ([5984276](https://github.com/umbraco/Umbraco.AI/commit/5984276e463b7dccd625edf1181c4c950b6555a7))
* **core,agent,prompt:** Properly block save on duplicate alias via validation messages ([908d1c8](https://github.com/umbraco/Umbraco.AI/commit/908d1c8592755e08a88e92ef0e246b0783479da5))
* **core,agent,prompt:** Use setCustomValidity for visual error display ([346f0e8](https://github.com/umbraco/Umbraco.AI/commit/346f0e8ad04776c0b39c67d39695ce00962c7520))
* **core,agent:** Fix breaking unit tests ([14f9c47](https://github.com/umbraco/Umbraco.AI/commit/14f9c4705fa50065501df3c4b88357db185d2858))
* **core,tools:** Fix TypeScript compilation errors ([feae61a](https://github.com/umbraco/Umbraco.AI/commit/feae61a279c8181e189c4206a29375309078cb7c))
* **core:** Actually write the entity key to the system prompt as context ([fb5cefd](https://github.com/umbraco/Umbraco.AI/commit/fb5cefd48c38ef9c0310d3cd62aaf0b7ac10d721))
* **core:** Add AISettingsEntity to migration designer files ([bc5cd43](https://github.com/umbraco/Umbraco.AI/commit/bc5cd4364ec701739e2266b5f521f75ef77178b0))
* **core:** Add missing localization keys for workspace labels ([77c3722](https://github.com/umbraco/Umbraco.AI/commit/77c37228fc36a87fa364b60b17e8cd9e32773337)), closes [#2](https://github.com/umbraco/Umbraco.AI/issues/2)
* **core:** Add null check for userGroupId from picker ([138ac4e](https://github.com/umbraco/Umbraco.AI/commit/138ac4ee0445943c3a720b0cda2dfe1bd89d4550))
* **core:** Fixed core package being too liberal with the umbraco-marketplace tag ([5c660a0](https://github.com/umbraco/Umbraco.AI/commit/5c660a07e6352df18265eac43f52bf47ea660cb9))
* **core:** Include AISettings table in GUID user ID migration ([96c76fa](https://github.com/umbraco/Umbraco.AI/commit/96c76fa2e867ca4f7b519f50afaba06daabe7942)), closes [#44](https://github.com/umbraco/Umbraco.AI/issues/44)
* **core:** Instantiate UmbUserGroupItemRepository directly ([90486e5](https://github.com/umbraco/Umbraco.AI/commit/90486e511dfd66c81d001382a884b6d113af36c7))
* **core:** Make ToolScopeMapDefinition public for auto-discovery ([a14e2ce](https://github.com/umbraco/Umbraco.AI/commit/a14e2cefbeed23bab1e9ad76334f30c3a51e0314))
* **core:** Register ToolScopeMapDefinition with DI container ([7d4b114](https://github.com/umbraco/Umbraco.AI/commit/7d4b11405c0088599b7e79a00092aadd4d3f6d85))
* **core:** Reload tool picker items when frontendTools property changes ([7babd11](https://github.com/umbraco/Umbraco.AI/commit/7babd114e5790991599278f7e83f1e543854fffc))
* **core:** Use relative imports in tool-scope-permissions component ([47bf187](https://github.com/umbraco/Umbraco.AI/commit/47bf187618469296ba79a2bffc8be5cd37f9ba65))
* **core:** Use user group repository instead of direct API access ([e8a2998](https://github.com/umbraco/Umbraco.AI/commit/e8a2998080e39fff85c8ff877800a8f693d4a95c))
* **frontend:** Fix TypeScript compilation errors for workspace validation ([277abc6](https://github.com/umbraco/Umbraco.AI/commit/277abc61b519655bd3c989d35e5850011d5e265f))
* **frontend:** Validate auto-generated aliases on name change ([35dbe84](https://github.com/umbraco/Umbraco.AI/commit/35dbe848759643e2176e241ff6bf05e8455d8573))

### refactor

* **core:** Extract toCamelCase to shared utility ([4ebdc74](https://github.com/umbraco/Umbraco.AI/commit/4ebdc740bf831ff8031db0b7d81c9c834e786836))
* **core:** Move tool scope permissions component to Core ([e084fab](https://github.com/umbraco/Umbraco.AI/commit/e084fab20d1d64a39fab1eb9041cff7f8d093bd6))
* **core:** Remove unused DetailLevel setting and set PersistX defaults to true ([d9c8a75](https://github.com/umbraco/Umbraco.AI/commit/d9c8a757756a52d4e07a330ef143af239999e74a))
* **core:** Update tool scope permissions export path ([644967f](https://github.com/umbraco/Umbraco.AI/commit/644967f8ed88b6d5b19748bfddba0b66bd1947bc))

## [1.0.1](https://github.com/umbraco/Umbraco.AI/compare/Umbraco.AI@1.0.0...Umbraco.AI@1.0.1) (2026-02-04)

### ⚠ BREAKING CHANGE

* **core:** Removes the DetailLevel setting from audit logs and changes
default persistence behavior.

- Remove AIAuditLogDetailLevel enum (was never checked in code)
- Remove DetailLevel from AIAuditLog model and AIAuditLogEntity
- Remove DetailLevel from API response models
- Change PersistPrompts default from false to true
- Change PersistResponses default from false to true
- Keep PersistFailureDetails default as true
- Create database migrations to drop DetailLevel column (SQL Server & SQLite)
- Update docs to reference PersistPrompts/PersistResponses

The three boolean flags provide clearer, more flexible control than abstract
detail levels. Users can still disable any persistence option in
appsettings.json if needed for privacy.

### feat

* add missing properties to uaiProfile ([701c738](https://github.com/umbraco/Umbraco.AI/commit/701c7383cc26e1fdc7c2d81c7bb17d0797435b54))

### fix

* **core:** Fixed core package being too liberal with the umbraco-marketplace tag ([5c660a0](https://github.com/umbraco/Umbraco.AI/commit/5c660a07e6352df18265eac43f52bf47ea660cb9))

### refactor

* **core:** Remove unused DetailLevel setting and set PersistX defaults to true ([d9c8a75](https://github.com/umbraco/Umbraco.AI/commit/d9c8a757756a52d4e07a330ef143af239999e74a))

## [1.0.0] - 2026-02-03

Initial release.

[1.0.0]: https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI@1.0.0
