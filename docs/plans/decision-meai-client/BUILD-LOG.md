# Build log

PR: https://github.com/umbraco/Umbraco.AI/pull/884
Demo site: https://localhost:44307 | start: cd demos/v19/Umbraco.AI.DemoSite && dotnet run --launch-profile DemoSite | log: /private/tmp/claude-501/s/406309615798/scratchpad/demo-v19.log

- **T1** v19 demo site generated (demos/v19, WorktreeDevPort present), running on :44307 with Experimental:Decision on; anthropic-demo/openai-demo seeded, typesafe-demo connection + typesafe-decision profile created; baseline POST decision/ask (binary, 'Is Copenhagen the capital of Denmark?') returned 200, trueProbability 0.99, model jev-1.14.0
- **T2** `0193a266d` Core + Tests.Common build (0 errors); Core unit tests via temp project excluding 64 Web-dependent files: 2377 passed, 0 failed, 6 skipped (T3/T5 pending specs); real Tests.Unit/Integration/Web/TypeSafe/Agent/Automate NOT built (blocked until T8+); format + pre-review checks clean; review PASS round 1; smoke substitute: AIDecisionServiceRealPipelineTests through real service/factory/middleware pipeline, no live demo-site smoke (site can't rebuild with Web broken)
