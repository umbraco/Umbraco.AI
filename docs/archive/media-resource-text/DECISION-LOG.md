# Decision log: Media resources that read the file

- **08-12-2026** Extracted text lives in its own cache table keyed by media item, not on the
  context. Why: one copy per file, contexts keep version history, and Deploy shouldn't move
  large text. Rejected: storing it on the context; adding a property to the site's media types.
- **08-12-2026** Reading a file is two steps: the media resolver loads it, a file handler turns
  it into text. Built-in handlers need to return full text, not cut at 100,000 characters.
- **16-12-2026** PDF reading goes in Core with PdfPig, not in an optional package. Why: Word,
  Excel and PowerPoint reading already ships in Core with `DocumentFormat.OpenXml`, and PdfPig
  is pure .NET with no dependencies on .NET 8+. Rejected: a separate `Umbraco.AI.Pdf` package;
  Microsoft.Extensions.DataIngestion (preview, no pure .NET PDF reader).
- **16-12-2026** No clash with Umbraco.ExaminePDF: same NuGet id `PdfPig`, floor no higher than
  ExaminePDF's on each line, no tight upper cap, only the text API ExaminePDF uses, never
  register its `IPdfTextExtractor`. Why: ExaminePDF skips its whole PDF index setup if one is
  already registered.
- **16-12-2026** Chat PDFs: providers declare per model whether it reads PDFs, through model
  metadata. Declared yes passes the PDF through; no or not declared sends our text. Why: the AI
  reads charts and scans better than we do when it can. Model metadata is the provider-owned
  channel for facts that drive behaviour (model-facts decision log, 08-10-2026) and Core
  enforces declarations itself (#283). Not chosen because image generation used it first.
- **16-12-2026** No retry with text after a provider rejects a PDF. Why: keeps the rule simple;
  the declaration is the whole rule.
- **16-12-2026** Ships on v17, v18 and v19 together. Why: all three lines are in active support
  for features, and the new Core table needs the same migration id on each line.
- **16-12-2026** PDF is part of this feature's first release, not a later slice. Why: the case
  that started it, a marketing playbook, is a PDF.
- **16-12-2026** Brief approved with all 7 guesses as written (audience, on-demand measure, one
  release with PDF, no chunked search, no scanned PDFs, no Content resource file text or old
  Office formats, kill criterion).
- **16-12-2026** (feature-design) Cache freshness by the media item's `umbracoFile` path and
  `umbracoBytes`, checked on read. Rejected: a file hash updated by a media saved handler (needs
  the file read on every save, and misses Deploy restores and other servers).
- **16-12-2026** (feature-design) Extract on first use plus a warm-up from the modal's size
  check. Rejected: a background job on media save (reads files no context uses; needs
  run-once handling across servers).
- **16-12-2026** (feature-design) Not building on `Microsoft.Extensions.DocumentExtraction`:
  preview, experimental (`MEDE0001`), no PDF reader. Revisit when it ships stable; the service's
  handler call has the same shape. Rejected for now, not forever.
- **16-12-2026** (feature-design) Chat PDF rule in a capability-level `DeclaredInputChatClient`
  with a new `GetInputSupport(modelId)` hook. Rejected: deciding in the outer file middleware
  (it doesn't know the model).
- **16-12-2026** (feature-design) Probe results: Anthropic (`document` block), OpenAI Responses
  (`input_file`) and Google (`inlineData`) adapters all send a PDF `DataContent`; PdfPig
  `[0.1.14, 0.999.999)` restores beside Umbraco.ExaminePDF 18.0.1 with one shared copy;
  `ContentOrderTextExtractor` keeps lines and table rows, word joining doesn't.
- **16-12-2026** (feature-design) Size check is generic (`MeasureAsync` on every resource type)
  and default injection mode is declared per resource type. Rejected: a media-only endpoint and
  a frontend check for the "media" type id.
- **16-12-2026** ARCHITECTURE.md and SPEC.md approved in the preview, with their 9 guesses as written
  (PDF-declaring providers, audio skipped, PDF page lines, size row for every type, unsupported
  files not stored, 20,000 Always cap, 20,000/50,000 fetch pages, 50 MB / 2,000,000 limits,
  5-second first read) and the three modal mockups.
- **16-12-2026** (feature-plan) Build on `v18/dev` first, then port to v17 and v19 (T29, T30).
  The migration id is recorded at T5 so both ports reuse it.
- **16-12-2026** (feature-plan) Handler truncation moves (T2) before the PDF handler (T3) and
  the text service (T4), so nothing is built on top of the 100,000 cut.
- **16-12-2026** (feature-plan) The backoffice tasks (T22 to T26) wait for the generated client
  (T17), so the modal is never built against hand-typed API shapes.
- **16-12-2026** (feature-plan) Docs (T31) depend on the end-to-end check (T27), not the ports,
  so they can be written while the ports are reviewed.
- **16-12-2026** (feature-plan) Pending specs written to the plan folder's `specs/`, mirroring
  repo paths, not straight into the test projects. `feature-build` needs a tree that's clean
  apart from the plan folder before it commits the plan and cuts the worktree. Each task copies
  its specs in first.
- **16-12-2026** Handlers return full text and the 100,000-char cut lives only in AIFileProcessingChatClient; MediaEntityAdapter calls handlers directly with no cap until T13, so do not release or port between T2 and T13 (feature-build, task T2, agent)
- **16-12-2026** PDF handler registered now, so chat PDFs become text via AIFileProcessingChatClient until T15 restores pass-through for models that read PDFs; do not release or port between T3 and T15 (feature-build, task 3, agent)
- **16-12-2026** T15 DeclaredInputChatClient must catch a throwing PDF handler (encrypted/damaged) when falling back to text, or the whole chat turn fails (feature-build, task 3, reviewer finding, agent)
- **16-12-2026** Unreadable file (resolver returns null) returns Failed without storing, so it heals after Deploy restores; only handler exceptions store Failed (feature-build, task T4, agent)
- **16-12-2026** When umbracoBytes is missing, size is checked on the loaded bytes before the handler runs and TooLarge is stored (feature-build, task T4, agent)
- **16-12-2026** AIMediaText bookkeeping fields use internal set; T5 needs Persistence in Core InternalsVisibleTo (feature-build, task T4, agent)
- **16-12-2026** UpsertAsync stores SourcePath and MediaType as empty string when null (NOT NULL columns) and sets ExtractedUtc when default (feature-build, task 5, agent)
- **16-12-2026** AIMediaText.FileName is not persisted: ARCHITECTURE has no column for it, so it reads back null (feature-build, task 5, agent)
- **16-12-2026** Deleted handler calls the internal repository directly, as IAIMediaTextService is public and read-only and keeps no cache (feature-build, task 6, agent)
- **16-12-2026** Routed the media-delete cleanup through the service: new internal IAIMediaTextCleanup implemented by AIMediaTextService, so AIMediaTextDeletedHandler no longer touches IAIMediaTextRepository (root CLAUDE.md Repository Access Pattern); public IAIMediaTextService stays read-only (feature-build, task 7, agent)
- **16-12-2026** MediaResourceType gets a new 5-arg ctor with IAIMediaTextService; old 4-arg ctor kept [Obsolete, removed in v20] proxying via StaticServiceProvider (feature-build, task 8, agent)
- **16-12-2026** Spec under-limit tests use Lines(19_050) because the processor end-trims output; a limit of 0 or less turns the cut off; a cut with no line break (or at index 0) falls back to the limit (T11, feature-build, agent)
- **16-12-2026** Offset <=0 is treated as 0, MaxCharacters <=0 uses the default page size, and FetchPage options <=0 fall back to 20,000/50,000 (feature-build, task T12, agent)
- **16-12-2026** NextOffset is the index of the line break, so the next page starts with a newline, matching the pointer note's offset (feature-build, task T12, agent)
- **16-12-2026** Cut rule shared via internal AIInjectedTextCut between AIContextProcessor and MediaEntityAdapter; GetContextResourceTool's windowed cut left alone, different semantics (feature-build, task T13, agent)
- **16-12-2026** Non-GUID entity Unique or non-Extracted status returns the metadata-only baseline (feature-build, task T13, agent)
- **16-12-2026** AIModelInputSupport lives in Models/ beside AIModelSettingsSupport (namespace Umbraco.AI.Core.Models), not Providers/ as PLAN says (feature-build, task T14, agent)
- **16-12-2026** A PDF attachment whose handler throws (encrypted or damaged) or yields no text is sent as '[File: name]' plus 'No text could be read from this PDF.' and a warning is logged, so the chat turn never fails (feature-build, task 15, agent)
- **16-12-2026** With no known model id, a PDF is treated as not natively supported and sent as text (feature-build, task 15, agent)
- **16-12-2026** A PDF sent as application/octet-stream with a .pdf name still becomes text through the extension fallback, even for a model that reads PDFs; relabelling it as application/pdf is a possible follow-up (feature-build, task 15, agent)
- **16-12-2026** T16 (feature-build, task 16, agent): Measure endpoint returns detail as the English string from core, with a camelCase status the frontend localizes; a code+numbers shape is only needed if the detail line must be localized.
- **16-12-2026** T16 (feature-build, task 16, agent): POST measure needs back-office access only, no AI section policy, like shared lookups; media reads are gated per acting user inside MediaResourceType; recorded as an AreaWrite authorization-test exception.
- **16-12-2026** T16 (feature-build, task 16, agent): defaultInjectionMode is a PascalCase string with [Required] and default Always, matching ContextResourceModel.InjectionMode, to avoid a breaking required member.
- **16-12-2026** T16 (feature-build, task 16, agent): Controller binds settings only to return 400, then passes raw settings to MeasureAsync so settings resolve once, as AIContextProcessor does.
- **16-12-2026** Pdf support comes from the models API capabilities.pdf_input, with an ID allow-list (claude-3-5/3-7, opus/sonnet/haiku-N) only as fallback (feature-build, task 18, agent)
- **16-12-2026** OpenAI declares input.pdf by an ID pattern (gpt-4o, gpt-4.1/4.5, gpt-5/6, o1/o3/o4 minus mini/preview) because OpenAI's models list reports only id/owner/created, nothing usable (feature-build, task T19, agent)
- **16-12-2026** Reviewer suggestion left open: ^gpt-4o also matches gpt-4o-audio-preview and gpt-4o-search-preview, which take no image input; add a negative lookahead if it shows up (feature-build, task T19, agent)
- **16-12-2026** Gemini PDF support is a model-ID pattern (^gemini-(1.5|2+)- plus the existing IsChatModel exclusions for image/tts/audio/computer-use) because Google's models list reports no input modalities; gemini-1.0/gemini-pro and rolling *-latest aliases stay undeclared (feature-build, task T20, agent)
- **16-12-2026** Silent provider was a local mock OpenAI-compatible server, since no real undeclared chat model was available on the account (feature-build, task T21, agent)
- **16-12-2026** No-file-picked is decided on the client (media type id + empty media setting, named constants) and skips the server call, because the server has no 'no file' status (feature-build, task T23, agent)
- **16-12-2026** The server's detail line is shown under the headline for ok/empty/unsupported; headline is localized from status+numbers. detail is the only carrier of file name/page count (feature-build, task T23, agent)
- **16-12-2026** Mockup's extra 'The AI reads it in parts when it needs it.' sentence is not shown; detail line is the server text only (feature-build, task T23, agent)
- **16-12-2026** 'Too large to read (over 50 MB)' hard-codes 50 MB per SPEC; the response carries no limit (feature-build, task T23, agent)
- **16-12-2026** Description help text switches to a localized 'Required for On-Demand...' line only in On-Demand; the Always wording stays the existing hard-coded text (feature-build, task 24, agent)
- **16-12-2026** Reviewer suggestions (role=alert, invalid class on input, localize Always help text) left out as non-blocking (feature-build, task 24, agent)
- **16-12-2026** Limit in the warning is computed in words as round(limit*words/characters), with a characters fallback, so it differs slightly from the mockup's fixed 3,300 (feature-build, task T25, agent)
- **16-12-2026** Media item in the options modal uses the standard media picker card, without the mockup's path and file size (size shows in the Size line) (feature-build, task T26, agent)
- **16-12-2026** Your AI personal resources offer the Media type, answering the BRIEF open question (feature-build, task T26, agent)
- **16-12-2026** v19 port: ExaminePDF has no CMS 19 release, so the PdfPig floor stays [0.1.14, 0.999.999) on v19 (feature-build, T30, agent)
- **17-12-2026** Add a contents list (`sections`) to `get_context_resource`, built from Markdown headings in the final text, with PDF bookmarks written in as headings; built on this PR and ported (user)
- **17-12-2026** Scanner returns the tool's ContextResourceSection record, so it is tied to the tool result shape; revisit if reused outside the tool (feature-build, task T32, agent)
- **17-12-2026** Over the cap, the deepest levels are dropped until the rest fit; if the shallowest level alone overflows, the first N of it are kept (feature-build, task T32, agent)
- **17-12-2026** Heading level is bookmark tree depth + 1 (capped at 6), so a skipped non-document parent still counts a level (feature-build, task T33, agent)
- **17-12-2026** A broken bookmark outline falls back to no headings instead of failing the PDF read (feature-build, task T33, agent)
- **17-12-2026** T34 smoke: sections list includes media wrapper headings, accepted (feature-build, task T34, user)
- **17-12-2026** Obsoletions added by this branch say "Will be removed in v21." now v19 is released (PR review, user)
- **17-12-2026** The file handler collection is passed through the DeclaredInputChatClient constructor, resolved once in the capability base (PR review, user)
- **17-12-2026** AIContextSectionScanner moved from Contexts to Tools/Context so Contexts no longer imports Tools.Context (PR review, user)
- **17-12-2026** Follow-up cleanup: one internal handler lookup and shared PDF/"File content" constants, FileProcessingHandlers moved to chat capability bases only, import grouping fixed. The 100-page PDF timing test (SPEC target 4, under 5 s) became a page count assertion, so the speed target is now checked by hand only. No items skipped (PR follow-up, agent)
