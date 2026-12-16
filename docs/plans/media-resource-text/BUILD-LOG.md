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
