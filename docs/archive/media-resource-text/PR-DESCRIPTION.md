[Plan (archived)](https://github.com/umbraco/Umbraco.AI/blob/52bc7ee6670a22fde19293b67e1bc8338752f127/docs/archive/media-resource-text) | [Docs PR (draft)](https://github.com/umbraco/UmbracoDocs/pull/8916) | [v17 port (draft)](https://github.com/umbraco/Umbraco.AI/pull/885) | [v19 port (draft)](https://github.com/umbraco/Umbraco.AI/pull/886)

## Why the change

A Media resource on an AI context now sends the AI what a Word file or PDF actually says, with a size check and paged, on-demand reading so a large file doesn't fill the context window.

## What it looks like

**Where to find it:** AI › Contexts › any context › Resources › Add resource › Media. The same modal opens in a Copilot Workspace project (Resources › Add) and in Your AI (avatar › Your AI › Resources › Add).

**Who can see it:** Anyone who can open the resource modal on those screens. The size check needs back-office access, and the media itself is checked per user.

| Before | After |
|---|---|
| ![Before](https://github.com/umbraco/Umbraco.AI/blob/52bc7ee6670a22fde19293b67e1bc8338752f127/docs/archive/media-resource-text/screenshots/resource-options-modal-before.png?raw=true) | ![After](https://github.com/umbraco/Umbraco.AI/blob/52bc7ee6670a22fde19293b67e1bc8338752f127/docs/archive/media-resource-text/screenshots/resource-options-modal-after.png?raw=true) |

A readable file shows its size. No file picked shows nothing.

![Size ok](https://github.com/umbraco/Umbraco.AI/blob/52bc7ee6670a22fde19293b67e1bc8338752f127/docs/archive/media-resource-text/screenshots/resource-options-modal-size-ok.png?raw=true)

An Always file that is too long shows a warning.

![Warning](https://github.com/umbraco/Umbraco.AI/blob/52bc7ee6670a22fde19293b67e1bc8338752f127/docs/archive/media-resource-text/screenshots/resource-options-modal-warning-after.png?raw=true)

On-Demand needs a description.

![Description error](https://github.com/umbraco/Umbraco.AI/blob/52bc7ee6670a22fde19293b67e1bc8338752f127/docs/archive/media-resource-text/screenshots/resource-options-modal-description-error.png?raw=true)

## How to verify

1. Open AI › Contexts, pick a context, Resources › Add resource › Media, and choose a PDF. You should see the word count and the On-Demand mode preselected.
2. Choose a large text file and switch to Always. You should see a warning with a word limit.
3. In On-Demand, clear the description. Add should be disabled and an error shows after you leave the field.
4. Save an On-Demand PDF resource, then ask an agent a question only the PDF answers. It should list the resource and read it in pages.
5. Replace the media file and ask again. The answer should come from the new file.
6. In Copilot, attach a PDF to a chat on an Anthropic model. It should be read natively. On a model that declares nothing, it should be answered from text.
7. Check as a user with no access to the media item. The size check should say the file is unavailable.
8. Contents list: save a PDF that has bookmarks (or a Word file with heading styles) as an On-Demand Media resource, then ask about a section late in the file. The first `get_context_resource` read should return `sections` with an offset each. The next call should use that offset and start at the section heading, with no `sections` on it. The list also shows the `# <name>` and `## File content` headings.

## Good to know

- New migration `20261216141651_UmbracoAI_AddMediaText`, the same id on every line. Run on SQLite only; SQL Server was read, not run.
- New dependency: PdfPig, floor 0.1.14 (0.1.12 on v17). Tested beside Umbraco.ExaminePDF 18.0.1.
- Ports: v17 draft [#885](https://github.com/umbraco/Umbraco.AI/pull/885), v19 draft [#886](https://github.com/umbraco/Umbraco.AI/pull/886).
- Docs draft [UmbracoDocs#8916](https://github.com/umbraco/UmbracoDocs/pull/8916) needs human review and must not merge before the release.
- `get_context_resource` now returns a `sections` contents list on the first read of a long resource, built from the Markdown headings in the final text. PDF bookmarks are written in as headings.
- Scanned PDFs with no text layer are read only by models that take PDFs natively.
- Obsolete messages added here say "Will be removed in v21." The old `MediaResourceType` constructor proxies through the service locator.
- The capability base classes still look up the file handler collection once through `StaticServiceProvider`, because constructor injection would break the public `AICapabilityBase(IAIProvider)` constructor. `DeclaredInputChatClient` itself takes the collection through its constructor.
- Before release: run the SQL Server migration on a real server, and check Google PDF support with a real key. Neither has been done.
- The Size line in the modal still says "over 50 MB" as fixed text, though the limit is a setting.
- The spec target of "one database query" for a cached read is really a CMS media lookup plus one row read.

## Change outline

How a file becomes text.

![Main flow](https://github.com/umbraco/Umbraco.AI/blob/52bc7ee6670a22fde19293b67e1bc8338752f127/docs/archive/media-resource-text/diagrams/main-flow.svg?raw=true)

How a chat PDF is handled per model.

![Chat PDF](https://github.com/umbraco/Umbraco.AI/blob/52bc7ee6670a22fde19293b67e1bc8338752f127/docs/archive/media-resource-text/diagrams/chat-pdf.svg?raw=true)

How the contents list is built.

```
get_context_resource (first read, text longer than one page)
  GetContextResourceTool.ExecuteAsync
+   AIContextSectionScanner.Scan(text, MaxSectionEntries)   // headings, skips code fences
+   -> Sections: [{ Title, Level, Offset }]                   // first read only
  next call with Offset = a section's Offset -> text starts at that heading

PdfFileProcessingHandler
+   ReadBookmarkHeadings(document)                         // "#" x (depth + 1) at the bookmark's page top
```

<details>
<summary>Checked and fine (4)</summary>

- Unreadable media is not stored as Failed, so it heals after a Deploy restore.
- A broken or encrypted PDF in chat never fails the turn; it sends a short "no text" note and logs a warning.
- Handlers return full text; the 100,000-character chat cut lives only in the file middleware.
- A 100-page PDF reads in about 415 ms against the 5 s target.

</details>

**Plan archived:** the plan is in [`docs/archive/media-resource-text/`](https://github.com/umbraco/Umbraco.AI/tree/52bc7ee6670a22fde19293b67e1bc8338752f127/docs/archive/media-resource-text). Once you've tested this, mark it ready for review.

<!-- described-at: 52bc7ee6670a22fde19293b67e1bc8338752f127 -->

🤖 Generated with [Claude Code](https://claude.com/claude-code)
