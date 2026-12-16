# Build log: media-resource-text

PR: https://github.com/umbraco/Umbraco.AI/pull/883

Demo site: https://localhost:44301 | start: `cd demos/v18/Umbraco.AI.DemoSite && dotnet run --launch-profile DemoSite` | log: /private/tmp/claude-501/s/630688948222/scratchpad/demosite-media-resource-text.log

## Tasks

- **T1** `0991a1eb2` Review PASS (1 round); dotnet build Umbraco.AI.slnx 0 errors; dotnet list shows PdfPig 0.1.14, no UglyToad package; no runtime change so no smoke
- **T2** `636894aee` Review PASS after 1 fix round (format); FileProcessing + MediaEntityAdapter unit tests 62 passed; dotnet format clean; no UI or endpoint change so no demo-site smoke (chat cap covered by AC6 specs through AIFileProcessingChatClient)
- **T3** `20f7a5c5f` Review PASS after 1 fix round (format only); build 0 errors; unit tests FileProcessing+Media 174 passed, MT4 AC1-3 specs green on PdfDocumentBuilder PDFs; dotnet format clean on new files; no UI or endpoint change, no demo-site smoke (handler wiring covered by unit specs)
- **T4** `d2f5df495` Review PASS after 3 rounds (findings: size limit with no umbracoBytes, unloadable file not stored as Failed, shared umbracoFile parser, format); build 0 errors; unit tests 2730 passed 0 skipped, media text specs MT2 AC1-4 + MT3 AC1/3/5/6 green; dotnet format verify clean; no entry point yet (DI is T7, EF is T5) so no demo-site smoke
- **T5** `1e34fafad` Migration id 20261216141651_UmbracoAI_AddMediaText (same on SqlServer and Sqlite; ports reuse it). Review PASS after 2 rounds (upsert race made last-write-wins with spec); build 0 errors; unit 2738 passed, integration 44 passed incl. MT2 repo specs and MT14 AC1 migration id specs; dotnet format clean on new files. SQL Server migration read, not run against a real server. No entry point yet (DI is T7) so no demo-site smoke
- **T6** `83d71abcc` Unit tests 7/7 in AIMediaTextFreshnessTests incl. MT2 AC5 (full unit suite 2739 passed); build ok; dotnet format clean; reviewer PASS round 1; no smoke, handler is registered in T7
- **T7** `74fe883e3` Review PASS (1 round); build 0 errors; unit 2739, integration 44, integration.cms 1 all pass; media tests 139 green; dotnet format clean on the 4 non-builder-extension files (the two UmbracoBuilderExtensions.cs files fail only on lines this task did not touch); live smoke on the v18 demo site (SQLite): migration 20261216141651_UmbracoAI_AddMediaText ran and umbracoAIMediaText exists, throwaway startup probe resolved IAIMediaTextService from DI, read a real .docx from the media library (Status=Extracted, text matched), row count 0 -> 1, then deleting the media item took it back to 0 (deleted handler registered and routed through the service). SQL Server NOT tested: the demo site only runs on SQLite, so the SQL Server savepoint retry path is not covered here.
- **T8** `e40893430` Review PASS round 1; build 0 errors; unit 2751 passed 0 skipped, MT1 AC1-7 + MT3 AC2/4/7 specs green; dotnet format verify clean on 6 files; live smoke on v18 demo site (SQLite) via chat/complete: txt media resource sent '## File content' with exact file text, audio and unsupported .bin sent details only; docx/pdf/tooLarge/empty covered by unit specs only
- **T9** `b0833b4ea` Unit tests 330 green (ResourceTypes/Contexts filter), reviewer PASS round 1 (2757 tests); smoke skipped: nothing exposes the mode until the API task T16
