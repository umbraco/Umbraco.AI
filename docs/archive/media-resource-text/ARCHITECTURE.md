# Architecture: Media resources that read the file

One Core service turns a media item into text: it checks a cache table, and on a miss loads the
file through the media resolver and runs the first file handler that accepts it, PDF included.
The Media resource and the Copilot media adapter both use it. A size guard in the context
processor and a paged `get_context_resource` keep large files from filling the request.

![Main flow](./diagrams/main-flow.svg)

> [!IMPORTANT]
> **5 guesses need your OK.**
>
> 1. **Anthropic, OpenAI and Google declare PDF input in this feature.** Each marks its
>    PDF-capable model families, the same way each already marks unsupported settings by model
>    pattern. Every other provider stays silent, so its models get text. The probe showed all
>    three adapters put the PDF on the wire (Anthropic `document`, OpenAI Responses
>    `input_file`, Google `inlineData`).\
>    *If not:* Core ships the hook only, and providers declare in follow-up PRs.
> 2. **The service skips audio.** Speech to text is a paid call. Caching would make it one call
>    per file, but a Media resource on an audio file still shouldn't spend money silently.\
>    *If not:* audio files get transcribed once and cached like any other file.
> 3. **PDF text uses PdfPig's `ContentOrderTextExtractor`, one page at a time, with a
>    `--- Page N ---` line between pages.** The probe showed it keeps lines and table rows;
>    ExaminePDF's word joining puts everything on one line. Page lines let the agent say where
>    something came from.\
>    *If not:* plain word joining, as ExaminePDF does.
> 4. **The size row and the On-Demand description rule apply to every resource type,** not only
>    Media. Both are cheap, and a Text resource can be large too.\
>    *If not:* only Media resources show a size and require a description.
> 5. **Unsupported files are not cached.** Finding no handler costs nothing, and not storing it
>    means a handler added later (a package, a Core update) is picked up at once.\
>    *If not:* store them too and clear them when the handler list changes.

## Decisions

- **One `IAIMediaTextService` in Core**, not the inline resolver-then-handler chain in
  `MediaEntityAdapter`. Two callers need it now, and a third (Search) may later.
- **Cache in a new `umbracoAIMediaText` table**, not on the context or the media item. One copy
  per file, contexts keep version history, and the site's media types aren't ours to change.
- **A cached row is fresh while the media item's `umbracoFile` path and `umbracoBytes` match**,
  checked on every read. Not a media saved handler. Replacing a file changes its path, so the
  check heals itself after Deploy restores, on load-balanced servers and with no event at all.
  A media deleted handler only tidies up rows.
- **Extract on first use, plus a warm-up when the item is picked in the resource modal**, not a
  background job on save. No work for files no context uses, and no "run once across servers"
  problem. The warm-up is the size check the modal already makes.
- **A stored `ExtractorVersion`.** Rows from an older version are re-read, so a better PDF
  reader reaches existing files without a manual clear.
- **Built-in handlers return full text; the 100,000-character chat cap moves into
  `AIFileProcessingChatClient`.** The handlers are `internal`, so `IAIFileProcessingHandler`
  doesn't change. The cap now applies to third-party handlers' output in chat too.
- **PDF reading in Core with PdfPig**, not an optional package. Matches OpenXml for Office
  files. NuGet id `PdfPig`, floor `0.1.12` on v17 and `0.1.14` on v18 and v19, upper bound
  `0.999.999`. Only `PdfDocument.Open`, `GetPages` and the layout extractor are used. Probe:
  restores beside `Umbraco.ExaminePDF` 18.0.1 with no warnings, one shared PdfPig. Never
  registers ExaminePDF's `IPdfTextExtractor`.
- **Not `Microsoft.Extensions.DocumentExtraction`.** It is the M.E.AI-style seam for this
  (`DocumentExtractionClient.ExtractAsync(Stream, identifier, mediaType)`), but it is preview,
  marked experimental (`MEDE0001`) and ships no PDF reader. The service's internal handler
  call has the same shape, so an adapter can replace it once that package is stable.
- **The chat PDF rule sits in a new `DeclaredInputChatClient`, installed by the chat capability
  bases next to `DeclaredSettingsChatClient`.** Only the capability layer knows the model. The
  outer `AIFileProcessingChatClient` passes PDFs through untouched, as it does today.
- **The declaration is a new capability hook, `GetInputSupport(modelId)`, folded into model
  metadata as `input.pdf`.** It mirrors `GetSettingsSupport` and is read at request time, not
  only from the model list (the Anthropic gap #283 found). Default interface member and
  virtual base method, so no provider breaks.
- **A generic size check on resource types** (`MeasureAsync`, default: resolve, format, count).
  Media overrides it to add the file status. Not a media-only endpoint, so every resource type
  gets a size row without new code.
- **Each resource type can set a default injection mode** (`DefaultInjectionMode` on its
  attribute, default `Always`). Media sets `OnDemand`. The frontend reads it from the resource
  type, so it never hard-codes "media".

## What changes

![Chat PDF rule](./diagrams/chat-pdf.svg)

**Server: Core**

```text
Umbraco.AI/src/Umbraco.AI.Core/
├── Media/
│   ├── IAIMediaTextService.cs           # GetMediaTextAsync(mediaKey); public
│   ├── AIMediaTextService.cs            # cache check, resolver, handler, save; internal
│   ├── AIMediaText.cs                   # result: text, characters, MIME, status, file name, pages
│   ├── AIMediaTextStatus.cs             # Extracted, Empty, Unsupported, TooLarge, Failed
│   ├── AIMediaTextOptions.cs            # Umbraco:AI:MediaText settings
│   ├── IAIMediaTextRepository.cs        # internal
│   ├── AIMediaTextDeletedHandler.cs     # MediaDeletedNotification, removes rows
│   └── AIMediaExtensionResolver.cs      # adds .pdf
├── FileProcessing/
│   ├── PdfFileProcessingHandler.cs      # PdfPig, ContentOrderTextExtractor; internal
│   ├── OpenXmlFileProcessingHandler.cs  # no truncation
│   ├── PlainTextFileProcessingHandler.cs # no truncation
│   └── AIFileProcessingChatClient.cs    # skips PDFs; applies the 100,000 cap itself
├── Contexts/
│   ├── AIContextProcessor.cs            # caps Always resources, adds the fetch note
│   ├── AIContextOptions.cs              # Umbraco:AI:Contexts settings
│   ├── AIContextResourceMeasurement.cs  # characters, words, status, detail
│   └── ResourceTypes/
│       ├── IAIContextResourceType.cs    # MeasureAsync (default member)
│       ├── AIContextResourceTypeBase.cs # virtual MeasureAsync
│       ├── AIContextResourceTypeAttribute.cs # DefaultInjectionMode
│       └── BuiltIn/
│           ├── MediaResourceType.cs     # adds file text; OnDemand default; MeasureAsync
│           └── MediaResourceData.cs     # FileText, FileStatus
├── Tools/Context/GetContextResourceTool.cs # offset, maxCharacters; finds capped Always too
├── EntityAdapter/Adapters/MediaEntityAdapter.cs # uses the service; capped
└── Providers/
    ├── IAICapability.cs                 # GetInputSupport; bases install DeclaredInputChatClient
    ├── AIModelInputSupport.cs           # bool? Pdf; ToMetadata()
    ├── DeclaredInputChatClient.cs       # swaps PDFs for text when not declared; internal
    └── CapabilitySettingsSupportProjection.cs # folds input support into metadata
```

`AIModelMetadataKeys` gains `InputPdf = "input.pdf"`, and `AIModelDescriptorExtensions` gains
`SupportsPdfInput()` returning `bool?`, like `SupportsImageEdit()`.

**Server: Persistence**

```text
Umbraco.AI/src/
├── Umbraco.AI.Persistence/MediaText/
│   ├── AIMediaTextEntity.cs
│   └── EFCoreAIMediaTextRepository.cs   # upsert by MediaKey; internal
├── Umbraco.AI.Persistence/UmbracoAIDbContext.cs # maps umbracoAIMediaText
├── Umbraco.AI.Persistence.SqlServer/Migrations/<id>_UmbracoAI_AddMediaText.cs
└── Umbraco.AI.Persistence.Sqlite/Migrations/<id>_UmbracoAI_AddMediaText.cs
```

**Server: Management API**

```text
Umbraco.AI/src/Umbraco.AI.Web/Api/Management/ContextResourceTypes/
├── Controllers/MeasureContextResourceTypeController.cs
└── Models/
    ├── MeasureContextResourceRequestModel.cs
    ├── ContextResourceMeasurementResponseModel.cs
    └── ContextResourceTypeResponseModel.cs   # defaultInjectionMode
```

**Backoffice**

```text
Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/
├── context/components/resource-list/
│   └── resource-options-modal.element.ts  # size row, default mode, warning, required description
├── context-resource-type/
│   ├── repository/                        # measure call
│   └── types.ts                           # defaultInjectionMode
└── api/                                   # regenerated client
```

The modal is shared, so the context editor, Copilot Workspace projects, the conversation
context panel and "Your AI" all get the change with no edits of their own.

**Providers**

```text
Umbraco.AI.Anthropic/src/Umbraco.AI.Anthropic/AnthropicChatCapability.cs  # GetInputSupport
Umbraco.AI.OpenAI/src/Umbraco.AI.OpenAI/OpenAIChatCapability.cs           # GetInputSupport
Umbraco.AI.Google/src/Umbraco.AI.Google/GoogleChatCapability.cs           # GetInputSupport
```

- **Dependencies:** `PdfPig` added to `Directory.Packages.props` and `Umbraco.AI.Core.csproj`.
- **Load balancing:** two servers may extract the same file at once. The upsert keeps the last
  write; both are the same text.
- **Lines:** same code and the same migration id on v17, v18 and v19. v17 uses PdfPig floor
  `0.1.12`.

Not touched: Deploy (the cache is rebuilt on each site; context and media already move),
search index (Search keeps indexing fields only), version history (the cache isn't versioned),
cache refreshers (no in-memory cache; the table is shared), audit log and usage (extraction
makes no AI call), public notifications (nothing for packages to hook yet).

## Data model

`umbracoAIMediaText`, one row per media item that has been read.

| Column | Type | Notes |
|---|---|---|
| MediaKey | uniqueidentifier | Primary key |
| SourcePath | nvarchar(1000) | `umbracoFile` value at read time |
| SourceBytes | bigint, null | `umbracoBytes` at read time |
| MediaType | nvarchar(255) | MIME type the handler read |
| Status | int | Extracted, Empty, TooLarge, Failed |
| Text | nvarchar(max), null | Null unless Extracted |
| CharacterCount | int | 0 unless Extracted |
| PageCount | int, null | PDFs only |
| ExtractorVersion | int | Re-read when lower than Core's |
| ExtractedUtc | datetime | |

- No foreign key to `umbracoNode`: the table must not block media deletes. The deleted handler
  removes rows.
- SQL Server: `nvarchar(max)`. SQLite: `TEXT`. Both from the one EF Core model.
