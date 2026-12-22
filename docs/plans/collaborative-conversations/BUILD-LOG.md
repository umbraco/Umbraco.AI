# Build log

Demo site: https://127.0.0.1:44301 · start: `cd demos/v18/Umbraco.AI.DemoSite && dotnet run --launch-profile DemoSite` · log: `/private/tmp/claude-501/s/573560283396/scratchpad/demo-site.log`

PR: https://github.com/umbraco/Umbraco.AI/pull/854 (draft, push after each finished task)

- **Baseline** (22-12-2026, after merging `v18/dev`): Workspace solution builds with 0 errors; 269 unit tests (3 skipped) and 11 integration tests pass; all frontends build.
- **T1** `70e0c46f2` Workspace solution build 0 errors; unit 285 passed, 3 skipped; integration 18 passed; format and pre-review checks clean; review PASS in 1 round; demo site smoke PASS through the Management API on SQLite (migration applied, old-form chat contexts read and saved, new project and chat with contexts saved and re-read; old-form project row not checked live, covered by integration test only; UI not driven). SQL Server: migration generated; its SQL scripts were applied up and down on a throwaway SQL Server 2022 container by the reviewer, but no site or repository run on SQL Server.
