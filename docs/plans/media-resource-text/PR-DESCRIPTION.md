[Plan folder](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text) | [Docs PR (draft)](https://github.com/umbraco/UmbracoDocs/pull/8916) | [v17 port (draft)](https://github.com/umbraco/Umbraco.AI/pull/885) | [v19 port (draft)](https://github.com/umbraco/Umbraco.AI/pull/886)

> [!IMPORTANT]
> **16 choices were made without you.** Please check each one.
>
> **1. Design: new table and migration**\
> Plan said: A cache table keyed by media item (ARCHITECTURE).\
> Built: [`umbracoAIMediaText` and migration `20261216141651_UmbracoAI_AddMediaText`](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Media/AIMediaTextService.cs#L11). Same id on all three lines. Run on SQLite only. The SQL Server migration was read, never run.
>
> - **A. Keep it, and run the SQL Server migration on a real server before release** *(recommended)*
> - B. Keep it and ship without the SQL Server run
>
>
> **2. Design: PdfPig dependency in Core**\
> Plan said: PdfPig in Core, floor no higher than ExaminePDF's.\
> Built: [`PdfPig` `[0.1.14, 0.999.999)`](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Directory.Packages.props#L97) (0.1.12 on v17). Restored beside Umbraco.ExaminePDF 18.0.1 with one shared copy (T28).
>
> - **A. Keep it in Core** *(recommended)*
> - B. Move PDF reading to an optional package
>
>
> **3. Design: public API added**\
> Plan said: A read-only `IAIMediaTextService`, `GetInputSupport` on chat capabilities, `MeasureAsync` on resource types.\
> Built: [`MediaResourceType`](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Contexts/ResourceTypes/BuiltIn/MediaResourceType.cs#L27) has a new 5-argument constructor. The old one stays, marked obsolete ("Will be removed in v21"), and proxies through the service locator.
>
> - **A. Keep as built** *(recommended)*
> - B. Make the new types internal until a second consumer needs them
>
>
> **4. Design: service locator in the chat PDF client**\
> Plan said: Nothing about how it finds the file handlers (not in DECISION-LOG).\
> Built: [`DeclaredInputChatClient` resolves the handlers through `StaticServiceProvider`](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Providers/DeclaredInputChatClient.cs#L79).
>
> - **A. Pass the handler collection in through the constructor** *(recommended)*
> - B. Keep the service locator
>
>
> **5. Design: the section scanner points the wrong way**\
> Plan said: Nothing about where it lives (DECISION-LOG T32: "revisit if reused outside the tool").\
> Built: [`AIContextSectionScanner`](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Contexts/AIContextSectionScanner.cs#L1) sits in `Core.Contexts`, imports `Core.Tools.Context` and returns the tool's `ContextResourceSection`. Contexts now depend on Tools, the reverse of the usual direction.
>
> - **A. Move the scanner to `Tools/Context`** *(recommended)*
> - B. Keep it in `Core.Contexts`
>
> **6. Design: a new setting and a new public result field**\
> Plan said: A `sections` list on `get_context_resource` (MT15). Nothing about a setting.\
> Built: [`AIContextOptions.MaxSectionEntries`](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Contexts/AIContextOptions.cs#L34) (default 100) and [`ContextResourceContent.Sections` with a public `ContextResourceSection` record](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Tools/Context/GetContextResourceTool.cs#L231).
>
> - **A. Keep both** *(recommended)*
> - B. Make the cap a fixed internal value
>
> **7. Behavior: who can call the size check**\
> Plan said: A generic size check on every resource type.\
> Built: [Back-office access only, no AI section policy](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Web/Api/Management/ContextResourceTypes/Controllers/MeasureContextResourceTypeController.cs#L83). Media is checked per user inside the resource type, so a user can't measure a file they can't read.
>
> - **A. Keep, like shared lookups** *(recommended)*
> - B. Require the AI section policy too
>
>
> **8. Behavior: no declaration means PDFs go as text**\
> Plan said: Declared yes passes the PDF through; no or not declared sends our text.\
> Built: [Any model that declares nothing gets our text](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Providers/DeclaredInputChatClient.cs#L79). A missing model id counts as "no".
>
> - **A. Keep. Safe default; a provider opts in** *(recommended)*
> - B. Send the PDF through unless a provider says no
>
>
> **9. Behavior: how each provider decides it reads PDFs**\
> Plan said: Providers declare it per model.\
> Built: Anthropic reads the API's `pdf_input` and falls back to an ID list ([capability](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI.Anthropic/src/Umbraco.AI.Anthropic/AnthropicModelCapability.cs#L15)). OpenAI ([ID pattern](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI.OpenAI/src/Umbraco.AI.OpenAI/OpenAIChatCapability.cs#L131)) and Google ([ID pattern](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI.Google/src/Umbraco.AI.Google/GoogleChatCapability.cs#L108)) match model IDs, because their model lists say nothing usable. Google was never checked live.
>
> - **A. Keep, and check Google with a real key before release** *(recommended)*
> - B. Leave OpenAI and Google undeclared until their APIs report it
>
>
> **10. Behavior: "one database query" target**\
> Plan said: A cached read costs one database query.\
> Built: [A cached read is a CMS media lookup plus one row read](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Media/AIMediaTextService.cs#L52). It needs the media item to check freshness.
>
> - **A. Keep, and reword the target to match** *(recommended)*
> - B. Skip the media lookup and trust the stored row
>
>
> **11. Behavior: On-Demand needs a description**\
> Plan said: On-Demand resources need a description.\
> Built: [The modal blocks Add and Save until one is entered](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/context/components/resource-list/resource-options-modal.element.ts#L115). A saved On-Demand resource with no description can't be saved again until one is added.
>
> - **A. Keep** *(recommended)*
> - B. Allow an empty description on existing resources
>
>
> **12. Behavior: the contents list includes the media wrapper headings**\
> Plan said: A list of the headings in the text (MT15).\
> Built: A Media resource's text starts with [`# <name>`](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Contexts/ResourceTypes/BuiltIn/MediaResourceType.cs#L128) and [`## File content`](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Contexts/ResourceTypes/BuiltIn/MediaResourceType.cs#L138), so both show in `sections`. Accepted at the T34 smoke test.
>
> - **A. Keep** *(recommended)*
> - B. Leave the wrapper headings out of the list
>
> **13. Behavior: what the list drops when it is too long**\
> Plan said: Nothing about a cap.\
> Built: [Over 100 entries, the deepest levels go first. If the top level alone overflows, the first 100 of it are kept](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/Contexts/AIContextSectionScanner.cs#L69).
>
> - **A. Keep** *(recommended)*
> - B. Always keep the first 100 headings, whatever their level
>
> **14. Behavior: PDF bookmarks become headings**\
> Plan said: Each bookmark is a heading at the top of its page (MT15 AC3).\
> Built: [Level is bookmark depth + 1, capped at 6](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/FileProcessing/PdfFileProcessingHandler.cs#L108), and [a broken outline gives no headings instead of failing the read](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Core/FileProcessing/PdfFileProcessingHandler.cs#L79).
>
> - **A. Keep** *(recommended)*
> - B. Fail the PDF read on a broken outline
>
> **15. UI: "over 50 MB" is typed into the text**\
> Plan said: 50 MB limit (SPEC).\
> Built: [`sizeTooLarge`](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/lang/en.ts#L151) says "over 50 MB", but the limit is a setting, so the text can be wrong.
>
> - **A. Return the limit from the size check and show it** *(recommended)*
> - B. Say "Too large to read" with no number
>
>
> **16. UI: three modal choices**\
> Plan said: The three mockups. Nothing about Your AI.\
> Built: [The warning limit is in words](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/context/components/resource-list/resource-options-modal.element.ts#L197), not the mockup's fixed 3,300. The media card has no path or file size. Your AI offers the Media type.
>
> - **A. Keep all three** *(recommended)*
> - B. Hide Media from Your AI
> - C. Add path and size back to the card
>
>
>
> | Mockup | Built |
> |---|---|
> | ![Mockup](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text/mockups/resource-options-media-always.png?raw=true) | ![Built](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text/screenshots/resource-options-modal-warning-after.png?raw=true) |


## Why the change

A Media resource on an AI context now sends the AI what a Word file or PDF actually says, with a size check and paged, on-demand reading so a large file doesn't fill the context window.

## What it looks like

**Where to find it:** AI › Contexts › any context › Resources › Add resource › Media. The same modal opens in a Copilot Workspace project (Resources › Add) and in Your AI (avatar › Your AI › Resources › Add).

**Who can see it:** Anyone who can open the resource modal on those screens. The size check needs back-office access, and the media itself is checked per user.

| Before | After |
|---|---|
| ![Before](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text/screenshots/resource-options-modal-before.png?raw=true) | ![After](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text/screenshots/resource-options-modal-after.png?raw=true) |

A readable file shows its size. No file picked shows nothing.

![Size ok](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text/screenshots/resource-options-modal-size-ok.png?raw=true)

An Always file that is too long shows a warning.

![Warning](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text/screenshots/resource-options-modal-warning-after.png?raw=true)

On-Demand needs a description.

![Description error](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text/screenshots/resource-options-modal-description-error.png?raw=true)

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

## Change outline

How a file becomes text.

![Main flow](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text/diagrams/main-flow.svg?raw=true)

How a chat PDF is handled per model.

![Chat PDF](https://github.com/umbraco/Umbraco.AI/blob/3eab931d3c46e18660d94aafb919b7639ed352e6/docs/plans/media-resource-text/diagrams/chat-pdf.svg?raw=true)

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

**Before merge:** once you've tested this, run `/pr-ready` to archive its plan and mark this ready for review.

<!-- described-at: 3eab931d3c46e18660d94aafb919b7639ed352e6 -->

🤖 Generated with [Claude Code](https://claude.com/claude-code)
