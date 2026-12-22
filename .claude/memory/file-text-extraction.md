---
name: file-text-extraction
description: how Core reads file text (PDF/Office) for Media resources and chat; headings feed sections, ExtractorVersion, PdfPig coexistence with ExaminePDF
type: decision
---

Core reads file text itself: `PdfFileProcessingHandler` (PdfPig) and `OpenXmlFileProcessingHandler`
(Word/Excel/PowerPoint). Media resource text is cached in `umbracoAIMediaText` by
`IAIMediaTextService` until the file changes.

- Extractors write structure as Markdown headings (Word heading styles, `## Slide n`, `## <sheet>`,
  PDF bookmarks at the top of their page). `get_context_resource` builds its `sections` contents
  list from those headings, so a new extractor should emit them too.
- Any change to an extractor's output bumps `AIMediaTextService.ExtractorVersion`, or stored text
  stays stale.
- PdfPig must coexist with Umbraco.ExaminePDF: same `PdfPig` NuGet id, floor no higher than
  ExaminePDF's on each line, no tight upper cap, text API only, never register its
  `IPdfTextExtractor`.

**Why:** decided in the media-resource-text feature (#883 v18, #885 v17, #886 v19), Dec 2026.
**How to apply:** when touching file processing, adding a file type, or bumping PdfPig.
