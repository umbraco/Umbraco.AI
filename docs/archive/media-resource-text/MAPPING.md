# Mapping: Media resources that read the file

> Design input for `feature-design`, written 16-12-2026 while mapping the feature. Not a phase
> file: the problem and scope live in [BRIEF.md](./BRIEF.md), agreed decisions in
> [DECISION-LOG.md](./DECISION-LOG.md). `feature-design` turned this into ARCHITECTURE.md and SPEC.md (16-12-2026). Where they differ, they win.

A Media context resource today gives the AI the media item's name, file URL and property values.
It never reads the file. A marketing playbook uploaded as a Word file or PDF is just a link to the
model. This feature makes the Media resource send the file's **text**, without filling the
context window, and adds PDF reading.

Builds on the design review in the "Media resources (internal)" tab of
[Agent memory: talk with Bolette](https://claude.ai/artifact/Xbpp53hfSJUfc2aeeKi6Dc) (08-12-2026).

## What exists today

| Piece | Where | What it does | Gap for this feature |
|---|---|---|---|
| Media resource type | `Umbraco.AI.Core/Contexts/ResourceTypes/BuiltIn/MediaResourceType.cs` | Permission-checked snapshot of the item: name, URL, properties as JSON | Its own doc comment says "Core does not extract text from the binary itself" |
| Media resolver | `Umbraco.AI.Core/Media/IAIUmbracoMediaResolver.cs` | Finds a media item and loads its bytes and MIME type | Only knows the extensions in `AIMediaExtensionResolver`. No `.pdf` |
| File handlers | `Umbraco.AI.Core/FileProcessing/IAIFileProcessingHandler.cs` | Turn bytes into text. Built in: plain text/CSV/Markdown, Word/Excel/PowerPoint (OpenXml), audio (speech to text) | Built-in handlers cut text at 100,000 characters (`AIFileProcessingConstants`). No PDF handler |
| Chat file step | `AIFileProcessingChatClient` | Runs handlers on chat attachments. No handler = pass the file through | PDFs pass through to the provider, so only providers that read PDFs see them |
| Copilot media adapter | `EntityAdapter/Adapters/MediaEntityAdapter.cs` | When a media item is the open entity, chains resolver, then handler, then appends "File Content" | The chain is written inline here, blocking on async calls. It re-reads the file every turn |
| On-Demand resources | `Tools/Context/GetContextResourceTool.cs` | The agent sees only name + description and fetches the resource by id | Returns the whole resource. No size limit, no paging |

**The two steps are two systems.** The resolver loads a file. A handler turns it into text. The
Copilot adapter already does both, one after the other. That chain is the thing to lift out and
share.

## How it fits together

```mermaid
flowchart LR
    MR[Media resource<br/>ResolveDataAsync] --> TS[Media text service<br/>new, Core]
    MA[Copilot media adapter] --> TS
    TS -->|hit, same file hash| C[(umbracoAIMediaText<br/>cache table)]
    TS -->|miss or changed| R[Media resolver<br/>bytes + MIME]
    R --> H[File handlers<br/>full text, no cap]
    H --> C
    PDF[PDF handler<br/>PdfPig, Core] -. registers .-> H
    MS[Media saved / deleted<br/>notification] -->|invalidate| C
    MR --> F[FormatDataForLlm<br/>metadata + text]
    F -->|Always| P[Every request, capped]
    F -->|On-Demand| G[get_context_resource<br/>paged]
```

## Proposed design

1. **One shared media text service in Core.** For example `IAIMediaTextService.GetMediaTextAsync(mediaKey)`.
   It returns the text, its size, the MIME type and a status (extracted, unsupported, empty,
   failed). It uses the resolver, then the first handler that accepts the type. The Copilot media
   adapter moves onto it, so there is one way to read a media file.
2. **Handlers return the full text.** Move the 100,000-character cap out of the built-in handlers
   and into the chat file step. The built-in handlers are `internal`, so the public interface does
   not change. The cache then stores the whole file and serves it in pieces.
3. **Read once, cache the text.** A new Core table, for example `umbracoAIMediaText`, keyed by
   media key: file hash, MIME type, text, character count, extracted at, status. One row per file,
   shared by every context that points at it. It is a cache: safe to wipe, never deployed. Context
   versions stay small because the text is not stored on the context.
4. **Stay fresh.** A media saved handler drops the row when the file hash changes. A media deleted
   handler removes it. The next read extracts again.
5. **Media resource sends the text.** `MediaResourceType` keeps its permission check, then adds the
   cached text under the metadata. Audio stays excluded: speech to text is a paid call this
   always-on path must never trigger.
6. **Guard the context window.**
   - New Media resources default to On-Demand.
   - An Always resource over a size limit is cut, with a note telling the agent to fetch the rest
     with `get_context_resource`.
   - The resource editor shows the size ("about 18,000 words") and warns near the limit.
   - On-Demand files need a description. It is all the agent sees when deciding what to fetch.
7. **Fetch in pieces.** `get_context_resource` gains optional `offset` and `maxCharacters`
   arguments and returns the total size and the next offset. Its args record is public, so add the
   new arguments without breaking the existing constructor.
8. **PDF in Core.** A PDF handler built on PdfPig, next to the OpenXml handler. Chat attachments
   and media resources both get it through the shared handlers. See "PDF reading" for the rules
   that avoid clashing with Umbraco.ExaminePDF.

9. **Chat PDFs: let the AI read them when it can, fall back to our text when it can't.**
   - **Ask first.** Each provider declares, per model, whether it accepts PDF input. This uses the
     same per-model declaration providers already make for unsupported settings
     (`AIModelMetadataKeys`, enforced by `DeclaredSettingsChatClient`). A new key, for example
     `input.pdf`. The provider says it; Core keeps no list of models.
   - **Declared yes:** the chat file step passes the PDF through untouched, as today. The AI also
     sees charts, layout and scanned pages.
   - **Declared no, or not declared:** the chat file step swaps the PDF for our extracted text.
     Unknown means text, because text works everywhere.
   - **No retry on rejection.** Left out on purpose (16-12-2026). The declaration plus
     "unknown means text" is the whole rule.
   - **Why this channel:** model Metadata is the provider-owned, machine-readable channel for
     facts that drive behaviour, with governed keys and one reader each (model-facts decision log,
     08-10-2026). Declarations enforce themselves in Core (#283). A "reads PDFs" flag is that kind
     of fact. Read it at request time through a capability hook, not only from the model list:
     #283 found Anthropic declared only in `GetModelsAsync`, which under-enforced.
   - **Media resources always use text.** Context resources go into the request as text, and the
     cache and paging need text anyway. Native PDF reading is for chat attachments only.

**Later, not in this feature:** chunk and search inside big files (possibly through
Umbraco.AI.Search), and an AI-provider fallback for scanned PDFs that have no text layer.

## PDF reading

PDF reading goes in Core with PdfPig, the same way Word/Excel/PowerPoint reading already ships in
Core with `DocumentFormat.OpenXml` (`[3.5.1, 3.999.999)`, added 25-03-2026 in #102). The one thing
to settle is no clash with Umbraco's PDF search package, Umbraco.ExaminePDF.

**PdfPig today** ([NuGet](https://www.nuget.org/packages/PdfPig), [releases](https://github.com/UglyToad/PdfPig/releases)):
latest stable 0.1.16 (22-08-2026). Pure .NET, Apache 2.0, no dependencies on net8.0/net9.0 (net10.0
uses those builds). Below 1.0, so minor versions may change its API.

**Umbraco.ExaminePDF** ([NuGet](https://www.nuget.org/packages/Umbraco.ExaminePDF), [source](https://github.com/umbraco/UmbracoExamine.PDF)):

| ExaminePDF | Our line | PdfPig range it needs |
|---|---|---|
| 17.0.0 (27-11-2025) | v17 | `>= 0.1.12` |
| 18.0.1 (26-06-2026) | v18 | `>= 0.1.14` |
| none yet | v19 | |

**Rules that keep us from clashing:**

1. **Same package id: `PdfPig`.** Not `UglyToad.PdfPig`. Both ship the same `UglyToad.PdfPig.dll`,
   so two ids on one site would collide.
2. **Floor no higher than ExaminePDF's on that line:** `0.1.12` on v17, `0.1.14` on v18 and v19.
   NuGet picks the highest floor, so ours never forces a site up past what it already runs.
3. **No tight upper cap.** ExaminePDF has none. A cap below what a site already has would make
   restore fail. Use the repo's usual wide range, for example `[0.1.14, 0.999.999)`.
4. **Use only the text API ExaminePDF uses:** `PdfDocument.Open`, `GetPages`, `page.GetWords()`.
   That is the part least likely to change, so whichever version a site ends up with works for
   both packages. The breaking changes in 0.1.15 and 0.1.16 were in rendering and colour code.
5. **Don't register ExaminePDF's `IPdfTextExtractor`.** Its `AddExaminePdf` skips its whole PDF
   index setup if one is already registered. Our handler stays our own internal class.

**Other points:**

- ExaminePDF joins words with spaces because `page.Text` runs words together. We may want
  PdfPig's layout-aware extractors for better paragraphs; settle in design.
- **Known limits:** scanned PDFs return no text. Some unusual fonts return junk
  ([Umbraco docs](https://docs.umbraco.com/umbraco-cms/develop-with-umbraco/application-code/examine/pdfindex-multisearcher)).
- **Microsoft's libraries:** `Microsoft.Extensions.DataIngestion` has no pure .NET PDF reader. Its
  MarkItDown reader needs an external tool or MCP server. All of it is preview
  (11.1.0-preview, 08-12-2026). Not a fit today.
- **Adding `.pdf` to the media resolver** changes other callers. `get_umbraco_media` would start
  attaching PDFs to chat. Check each resolver caller before adding it.
- **Before building:** add a test site with both Umbraco.AI and Umbraco.ExaminePDF installed, and
  check restore, PDF indexing and our PDF handler all work.

## Phases

| # | Phase | Delivers | Depends on |
|---|---|---|---|
| 1 | Shared text service + full-text handlers | Copilot adapter moved onto the service, no behaviour change | |
| 2 | Cache table + freshness handlers | Text read once per file, migrations for SQL Server and SQLite | 1 |
| 3 | Media resource reads text | The main user-facing change | 2 |
| 4 | Context window guards | On-Demand default, Always cap, size in the editor, paged `get_context_resource` | 3 |
| 5 | PDF handler in Core | PDF text for media resources, and chat fallback | 1 (can run beside 2 to 4) |
| 6 | Per-model PDF declaration in chat | Native PDF where the model accepts it, text otherwise | 5 |

## Open questions

Moved to [BRIEF.md](./BRIEF.md) (guesses and unknowns).
