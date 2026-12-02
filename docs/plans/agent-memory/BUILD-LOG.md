# Build log: agent-memory

Demo site: https://127.0.0.1:44303 | start: `cd demos/v18/Umbraco.AI.DemoSite && dotnet run --launch-profile DemoSite` | log: /private/tmp/claude-501/-Users-matt-Documents-Work-Umbraco-Umbraco-AI/c579b430-01c6-497d-9997-611b4d7df7e7/scratchpad/demosite.log
PR: https://github.com/umbraco/Umbraco.AI/pull/811

## Tasks

- **T1** `994dfc620` Settings unit tests 204 passed/2 skipped (AC11 and an old PersonalContext spec pending); dotnet build Umbraco.AI.slnx ok; reviewer PASS round 1; smoke on demo site: GET settings 200 with additional {}, PUT unchanged 200, PUT unknown key 400 with built-ins unchanged (no screen)
- **T2** `9face361d` vitest src/settings 18 passed (AC5, AC6 specs now run); npm run build:core ok, new types in public rollup; reviewer PASS round 1; smoke on demo site: settings screen shows Defaults+Transparency, no console errors, PUT/GET carry additional {}, save persists after reload (no screen change to capture)
- **T3** `b470d7874` Settings unit tests 207 passed/2 skipped incl. new key-casing tests; dotnet build Umbraco.AI.slnx ok; dotnet format clean; reviewer FAIL round 1 (format only, fixed), correctness confirmed; smoke on demo site with throwaway panel (removed): panel shows after Transparency, PUT 200 then GET round-trips Test.Wire.Enabled true/false and survives reload, no console errors; first smoke found real bug (additional keys camel-cased, PUT 400) fixed
- **T49** `d01da0f68` Unit 2514 pass, Integration 42 pass, new Integration.Cms (UmbracoIntegrationTest, refreshers on) AC11 1 pass and red without RefreshAll; build ok; reviewer FAIL round 1 (test project missing from root slnx, fixed) then fix verified by listing tests; smoke on demo site: settings GET/PUT 200, log 'AI settings cache cleared' (no screen)
- **T30** `294a7d5ae` Unit 2532 pass/0 fail (PersonalContext 18 pass, 28 skipped are later tasks' specs); dotnet build Umbraco.AI.slnx ok; dotnet format clean; reviewer FAIL round 1 (format, fixed + duplicate-id guard) then PASS round 2; smoke on demo site restarted: migration applied, tables umbracoAIPersonalContext and umbracoAIPersonalContextResource exist, no errors in log (no screen)
- **T31** `2c6988609` Unit 2543 pass/0 fail (PersonalContext resolver 8 pass, AC12/AC13 still pending); dotnet build Umbraco.AI.slnx ok; dotnet format clean on changed lines; reviewer FAIL round 1 (personal resource id could override a site context resource, fixed with save-time refusal + specs) then PASS round 2; smoke: demo site restarted, answers 200, no startup errors (no screen)
