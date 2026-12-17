# Plan: Media resources that read the file

**31 tasks in 8 areas.** Build on `v18/dev` (`v18/topic/media-resource-text`), then port to
`v17/dev` and `v19/dev`. Paths are from the repo root. Specs live in
`Umbraco.AI/tests/Umbraco.AI.Tests.Unit/` and `.Integration/` unless a task says otherwise.

The pending specs are in [`specs/`](./specs/README.md), laid out by the path each file takes in
the repo. A task starts by copying its spec files into place (the table in `specs/README.md`
says which), then turns them green. They live in the plan folder until then so the trunk stays
clean before the build starts.

## Setup

- [x] **T1** - story: MT14 (AC2). Add `PdfPig` to the root `Directory.Packages.props` as
  `[0.1.14, 0.999.999)` under "Shared dependencies", next to `DocumentFormat.OpenXml`, and
  reference it from `Umbraco.AI/src/Umbraco.AI.Core/Umbraco.AI.Core.csproj`. NuGet id `PdfPig`,
  never `UglyToad.PdfPig`.
  Acceptance: `dotnet build Umbraco.AI/Umbraco.AI.slnx` passes; `dotnet list package
  --include-transitive` on Core shows `PdfPig` and no `UglyToad.PdfPig` package.
  depends-on: none

## Core: reading files

- [x] **T2** - story: MT8 (AC6). Remove truncation from `OpenXmlFileProcessingHandler` and
  `PlainTextFileProcessingHandler` (they return full text, `WasTruncated` false). Move the
  100,000-character cut and "[Content truncated due to size limits]" into
  `AIFileProcessingChatClient`, applied to every handler's result. `IAIFileProcessingHandler`
  is unchanged.
  Acceptance: MT8 AC6 specs green; existing `FileProcessing/` tests updated and green.
  depends-on: none. parallel-group: A

- [x] **T3** - story: MT4 (AC1, AC2, AC3), MT1 (AC2). Add `FileProcessing/PdfFileProcessingHandler.cs`
  (internal): `PdfDocument.Open`, `GetPages`, `ContentOrderTextExtractor.GetText(page)` per page,
  `--- Page N ---` before every page after the first. Add `public int? PageCount { get; init; }`
  to `AIFileProcessingResult` (init property, not a positional parameter, so it isn't breaking).
  Register the handler after the OpenXml one. Add `.pdf` → `application/pdf` to
  `AIMediaExtensionResolver`. Damaged or encrypted PDFs throw from `ProcessAsync`; callers
  handle it. Update the existing `AIMediaExtensionResolverTests` theory, which lists `.pdf` as
  unsupported.
  Acceptance: MT4 specs green against PDFs built in the test with `PdfDocumentBuilder`.
  depends-on: T1, T2

- [x] **T4** - story: MT1 (AC6, AC7), MT2 (AC1–AC4), MT3 (AC1–AC7). Add the media text service
  in `Umbraco.AI.Core/Media/`: `IAIMediaTextService` (public, `GetMediaTextAsync(Guid
  mediaKey, CancellationToken)`), `AIMediaTextService` (internal), `AIMediaText`,
  `AIMediaTextStatus` (Extracted, Empty, Unsupported, TooLarge, Failed), `AIMediaTextOptions`
  (`MaxFileSizeBytes` 52,428,800, `MaxStoredCharacters` 2,000,000), `IAIMediaTextRepository`
  (internal). Freshness by `umbracoFile` path and `umbracoBytes`, plus `ExtractorVersion`.
  Audio and types with no handler return Unsupported and store nothing. Failed is stored and
  logged once. Uses `IAIUmbracoMediaResolver` and the handler collection.
  Acceptance: MT2 AC1–AC4 and MT3 specs green with a fake repository and resolver.
  depends-on: T2

## Persistence

- [x] **T5** - story: MT2 (AC1, AC2), MT14 (AC1). Add `Umbraco.AI.Persistence/MediaText/AIMediaTextEntity.cs`
  and `EFCoreAIMediaTextRepository.cs` (internal, upsert by `MediaKey`), map
  `umbracoAIMediaText` in `UmbracoAIDbContext` as `ARCHITECTURE.md` "Data model" says, and add
  `UmbracoAI_AddMediaText` migrations to `Umbraco.AI.Persistence.SqlServer` and
  `Umbraco.AI.Persistence.Sqlite`. Record the migration id in `BUILD-LOG.md`: the ports reuse it. Put the same id in
  `AddMediaTextMigrationTests.RecordedMigrationId`, and add project references from the
  Integration test project to both persistence provider projects.
  Acceptance: repository integration specs green on SQLite; both migrations generated from the
  one model.
  depends-on: T4

- [x] **T6** - story: MT2 (AC5). Add `Media/AIMediaTextDeletedHandler.cs` for
  `MediaDeletedNotification`, removing rows for the deleted keys.
  Acceptance: MT2 AC5 spec green.
  depends-on: T5

- [x] **T7** - **wire: media text service into the Core composer.** story: MT2 (AC1). Register
  `IAIMediaTextService`, the repository, the deleted handler and the PDF handler; bind
  `AIMediaTextOptions` from `Umbraco:AI:MediaText` in `UmbracoBuilderExtensions`.
  Acceptance: the v18 demo site starts, the `umbracoAIMediaText` table exists in its database,
  and a resolved `IAIMediaTextService` reads a real `.docx` from the media library.
  depends-on: T3, T5, T6

## Core: contexts

- [x] **T8** - story: MT1 (AC1–AC7). `MediaResourceType` calls `IAIMediaTextService` after its
  permission check and adds `## File content` to `FormatDataForLlm`. `MediaResourceData` gains
  `FileText` and `FileStatus`. TooLarge and Empty add their one line (SPEC R7, R10). Update
  the class's doc comment (it says Core doesn't read the file).
  Acceptance: MT1 specs green, including the existing `MediaResourceTypeTests`.
  depends-on: T4

- [x] **T9** - story: MT11 (AC1, AC2). Add `DefaultInjectionMode` to
  `AIContextResourceTypeAttribute` (default `Always`), a default interface member on
  `IAIContextResourceType`, read from the attribute in `AIContextResourceTypeBase`. Media sets
  `OnDemand`.
  Acceptance: MT11 AC1–AC2 core specs green.
  depends-on: T8

- [x] **T10** - story: MT10 (AC1, AC5, AC6, AC8). Add `AIContextResourceMeasurement`
  (characters, words, status, detail) and `MeasureAsync(object? settings, CancellationToken)`:
  a default interface member and a virtual on the base (resolve, format, count). Media
  overrides it with the file status and "Read from <file>, N pages." detail. Unreadable
  (permission) returns `unavailable` with no counts.
  Acceptance: MT10 core specs green.
  depends-on: T9

- [x] **T11** - story: MT5 (AC1–AC4). Add `Contexts/AIContextOptions.cs`
  (`InjectedResourceMaxCharacters` 20,000, `FetchPageCharacters` 20,000,
  `FetchPageMaxCharacters` 50,000), bound from `Umbraco:AI:Contexts`. `AIContextProcessor` cuts
  injected resources at the last line break before the limit and adds the pointer note, for
  every resource type. Keep the cut resources' ids available to the tool (T12).
  Acceptance: MT5 specs green.
  depends-on: none. parallel-group: A

- [x] **T12** - story: MT6 (AC1–AC8). `GetContextResourceTool`: optional `Offset` and
  `MaxCharacters` on `GetContextResourceArgs`, keeping a constructor with the old
  `(Guid ResourceId)` signature; `ContextResourceContent` gains `TotalCharacters`, `Offset`,
  `NextOffset` as init properties. Looks in On-Demand resources and Always resources cut by T11.
  Update the tool's description to mention paging.
  Acceptance: MT6 specs green; a `GetContextResourceArgs(Guid)` call still compiles.
  depends-on: T11

- [x] **T13** - story: MT7 (AC1–AC3). `MediaEntityAdapter` uses `IAIMediaTextService` in place
  of its inline resolver and handler chain, and cuts file content at
  `InjectedResourceMaxCharacters` with "[Showing the first N of M characters.]". Keep the
  no-web-request guard.
  Acceptance: MT7 specs green; existing `EntityAdapter/` tests green.
  depends-on: T4, T11

## Core: chat PDFs

- [x] **T14** - story: MT9 (AC4). Add `Providers/AIModelInputSupport.cs` (`bool? Pdf`,
  `ToMetadata()`), `GetInputSupport(string modelId)` as a default member on `IAICapability` and
  a virtual on both capability bases, `AIModelMetadataKeys.InputPdf = "input.pdf"`,
  `AIModelDescriptorExtensions.SupportsPdfInput()` returning `bool?`, and fold it into model
  metadata in `CapabilitySettingsSupportProjection`.
  Acceptance: MT9 AC4 spec green with a test capability; silence leaves the key absent.
  depends-on: none. parallel-group: A

- [x] **T15** - story: MT8 (AC1–AC5). Add `Providers/DeclaredInputChatClient.cs` (internal):
  reads `GetInputSupport` for the request's model (options model id, else the bound one, as
  `DeclaredSettingsChatClient` does) and swaps PDF `DataContent` for `[File: <name>]` plus the
  PDF handler's text when not declared true. Install it in both `AIChatCapabilityBase`
  variants next to `DeclaredSettingsChatClient`, getting the handlers through
  `StaticServiceProvider`. `AIFileProcessingChatClient` passes `application/pdf` through.
  Acceptance: MT8 AC1–AC5 specs green, asserting on the messages the inner client receives.
  depends-on: T3, T14

## Management API

- [x] **T16** - story: MT10 (AC1, AC8, AC10), MT11 (AC1, AC2). Add
  `ContextResourceTypes/Controllers/MeasureContextResourceTypeController.cs`
  (`POST {id}/measure`), `MeasureContextResourceRequestModel`,
  `ContextResourceMeasurementResponseModel` (with `alwaysLimitCharacters` from
  `AIContextOptions`), and `defaultInjectionMode` on `ContextResourceTypeResponseModel` plus its
  mapping. 404 for unknown or internal types; 400 when settings don't bind.
  Acceptance: controller specs green for 200, 400 and 404.
  depends-on: T9, T10

- [x] **T17** - **wire: measure endpoint and default mode into the Management API.** story:
  MT10 (AC1), MT11 (AC1). Check the routes on the running demo site, then
  `npm run generate-client` for core.
  Acceptance: on the demo site, `POST /umbraco/ai/management/api/v1/context-resource-types/media/measure`
  with a real PDF's media key returns 200 with counts; `GET /context-resource-types` shows
  `defaultInjectionMode`; the generated client has both.
  depends-on: T7, T16

## Providers

- [x] **T18** - story: MT9 (AC1). `AnthropicChatCapability.GetInputSupport` declares `Pdf =
  true` for Claude models that read PDFs, by the same model matching the capability already
  uses for settings.
  Acceptance: MT9 AC1 spec green in `Umbraco.AI.Anthropic.Tests.Unit`.
  depends-on: T14. parallel-group: B

- [x] **T19** - story: MT9 (AC2). `OpenAIChatCapability.GetInputSupport` for OpenAI models that
  take file input on the Responses API.
  Acceptance: MT9 AC2 spec green in `Umbraco.AI.OpenAI.Tests.Unit`.
  depends-on: T14. parallel-group: B

- [x] **T20** - story: MT9 (AC3). `GoogleChatCapability.GetInputSupport` for Gemini models.
  Acceptance: MT9 AC3 spec green in `Umbraco.AI.Google.Tests.Unit`.
  depends-on: T14. parallel-group: B

- [x] **T21** - **wire: chat PDF rule through a real provider.** story: MT8 (AC1, AC3). On the
  demo site, attach a PDF in Copilot chat with the `anthropic-demo` profile, then with a
  provider that declares nothing.
  Acceptance: Anthropic answers from the PDF and the logged request carries a `document` block;
  the silent provider's request carries `[File: …]` text instead.
  depends-on: T7, T15, T18

## Backoffice

- [x] **T22** - story: MT11 (AC3). `resource-options-modal.element.ts` starts a new resource
  with `resourceType.defaultInjectionMode`; add it to `context-resource-type/types.ts` and its
  mapper.
  Acceptance: MT11 AC3 component spec green; `npm run build:core` passes.
  depends-on: T17

- [x] **T23** - story: MT10 (AC2–AC4, AC6, AC7, AC9). Size row in the modal's "General" box:
  measure call in the `context-resource-type` repository, debounced 500 ms on settings change,
  states from `SPEC.md` (Measuring…, Pick a file…, Size unknown, You can't read this file, Too
  large…). Strings as `uaiContext_*` localization keys. Match `mockups/resource-options-media.html`.
  Acceptance: MT10 modal specs green; `npm run build:core` passes.
  depends-on: T22

- [x] **T24** - story: MT12 (AC1–AC3). Required description when On-Demand: required marker,
  disabled Add, the validation message once touched, matching
  `mockups/resource-options-media-unreadable.html`.
  Acceptance: MT12 specs green.
  depends-on: T23

- [x] **T25** - story: MT13 (AC1, AC2). Warning under Injection Mode when Always and the
  measured characters are over `alwaysLimitCharacters`, matching
  `mockups/resource-options-media-always.html`.
  Acceptance: MT13 specs green.
  depends-on: T24

- [x] **T26** - **wire: the modal on every resource surface.** story: MT10 (AC2), MT11 (AC3),
  MT12 (AC1), MT13 (AC1). Smoke the modal on the demo site from the context editor, a Copilot
  Workspace project and "Your AI", and compare with the three mockups.
  Acceptance: screenshots match the mockups' layout on each surface.
  depends-on: T25

## End to end

- [x] **T27** - **wire: a Media resource from upload to answer.** story: MT1 (AC2), MT2 (AC2),
  MT5 (AC3), MT6 (AC3). On the demo site with Anthropic: add a 40-page PDF as an On-Demand Media
  resource, ask a question only page 30 answers, replace the file and ask again, then set a
  large resource to Always.
  Acceptance: the agent calls `get_context_resource` with offsets and answers from page 30; it
  answers from the replaced file; the Always request carries the cut text and pointer note.
  depends-on: T12, T13, T21, T26

## Shipping

- [x] **T28** - story: MT14 (AC2, AC3). Package test site with Umbraco.AI (this build) and
  Umbraco.ExaminePDF 18.0.1.
  Acceptance: restore has no PdfPig warning; an uploaded PDF shows in the PDF index and a Media
  resource on it sends its text.
  depends-on: T27

- [x] **T29** - story: MT14 (AC1). Port to `v17/dev` with `change-backport`: PdfPig floor
  `0.1.12`, the same `UmbracoAI_AddMediaText` migration id, UUI 1 differences in the modal.
  Acceptance: draft PR on `v17/dev` with build and tests green.
  depends-on: T28. parallel-group: C

- [x] **T30** - story: MT14 (AC1). Port to `v19/dev` with `change-backport`, same migration id.
  Acceptance: draft PR on `v19/dev` with build and tests green.
  depends-on: T28. parallel-group: C

- [x] **T31** - story: MT1 (AC1). Docs with `umbraco-docs-pr`: the Media resource reads files,
  PDF support, the size limits and settings, the `input.pdf` declaration for provider authors,
  on `17/`, `18/` and `19/ai-in-umbraco/`.
  Acceptance: draft docs PR open with local Vale and link checks passing.
  depends-on: T27

## Sections (added after the first build)

- [x] **T32** - story: MT15 (AC1, AC2, AC5, AC6). `get_context_resource` returns `sections` on
  the first read of a resource longer than one page: one shared internal scan of the final text
  the tool pages over for Markdown heading lines (`#` to `######`, skipping fenced code), giving
  title, level and offset. Capped (keep the top levels, at most 100 entries; the cap as an
  `AIContextOptions` setting). Left out when there's an offset, one page, or no headings. New
  optional `Sections` on `ContextResourceContent` (additive). Tool description says to use it.
  Acceptance: unit tests for each AC; offsets land on the heading line.
  depends-on: T12

- [ ] **T33** - story: MT15 (AC3). The PDF reader writes each bookmark (PdfPig
  `TryGetBookmarks`, nested, document bookmarks only) as a Markdown heading at the top of its
  page, after that page's `--- Page N ---` marker, level from nesting depth. No bookmarks: text
  unchanged. Bump `AIMediaTextService.ExtractorVersion` to 2 so stored text is read again.
  Acceptance: unit test with a bookmarked PDF; a PDF with no bookmarks gives the same text as
  before.
  depends-on: T32

- [ ] **T34** - **wire: the agent jumps to a section.** story: MT15 (AC1 to AC4). On the demo
  site with Anthropic: a bookmarked 40-page PDF and a Word file with heading styles as
  On-Demand Media resources; ask a question only one late section answers.
  Acceptance: the first read returns `sections`; the agent's next call uses a section's offset
  and answers from it.
  depends-on: T33

- [ ] **T35** - story: MT14 (AC1). Port T32 and T33 to the open v17 PR #885 and v19 PR #886
  branches with `change-backport`'s rules, and add a line on sections to the docs PR #8916.
  Acceptance: both port PRs build and test green with the new commits; docs PR updated.
  depends-on: T34
