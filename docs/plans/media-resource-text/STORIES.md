# Stories: Media resources that read the file

**14 stories, 68 criteria.** Story ids are used by `PLAN.md` and the spec files, so never
renumber them.

"Context builder" means anyone who adds resources: in a context, a Copilot Workspace project, a
conversation's context panel or "Your AI".

**Reading media files**

- [MT1](#mt1-a-media-resource-sends-the-files-text) A Media resource sends the file's text, 7 criteria
- [MT2](#mt2-stored-text-stays-in-step-with-the-file) Stored text stays in step with the file, 5 criteria
- [MT3](#mt3-big-damaged-and-scanned-files-fail-safely) Big, damaged and scanned files fail safely, 7 criteria
- [MT4](#mt4-pdf-text-keeps-its-pages) PDF text keeps its pages, 3 criteria

**Keeping the context small**

- [MT5](#mt5-a-large-always-resource-is-cut-with-a-pointer) A large Always resource is cut with a pointer, 4 criteria
- [MT6](#mt6-the-agent-reads-a-resource-in-pages) The agent reads a resource in pages, 8 criteria
- [MT7](#mt7-copilot-reads-the-open-media-file-within-the-limit) Copilot reads the open media file within the limit, 3 criteria

**Chat attachments**

- [MT8](#mt8-chat-pdfs-go-to-the-model-as-it-can-read-them) Chat PDFs go to the model as it can read them, 6 criteria
- [MT9](#mt9-providers-say-which-models-read-pdfs) Providers say which models read PDFs, 4 criteria

**Resource modal**

- [MT10](#mt10-the-modal-shows-how-big-a-resource-is) The modal shows how big a resource is, 10 criteria
- [MT11](#mt11-a-new-resource-starts-with-its-types-default-mode) A new resource starts with its type's default mode, 3 criteria
- [MT12](#mt12-on-demand-resources-need-a-description) On-Demand resources need a description, 3 criteria
- [MT13](#mt13-a-warning-when-always-is-too-big) A warning when Always is too big, 2 criteria

**Shipping**

- [MT14](#mt14-it-works-on-every-active-line-and-beside-examinepdf) It works on every active line and beside ExaminePDF, 3 criteria
- [MT15](#mt15-the-agent-jumps-to-a-section) The agent jumps to a section, 6 criteria

<details>
<summary>Ready and Done</summary>

**Ready:** role, capability and value stated; Given/When/Then criteria cover the happy path;
out of scope is explicit (see `BRIEF.md` "Not doing"); passes INVEST.

**Done:** every criterion passes as an executable spec, sad paths included; the reviewer
passes the task; the build and the touched product's tests pass; behaviour checked on the demo
site where a criterion names something a user sees.

</details>

---

## MT1: A Media resource sends the file's text

As a context builder,
I want a Media resource to send what the file says,
so that the agent can answer from a playbook I upload once instead of pasting it in.

**Happy path**

AC1: Word file
  Given a Media resource on a published `.docx` the acting user can read
  When the resource is resolved for a request
  Then its formatted text holds the item's details followed by a `## File content` section with
  the document's text

AC2: PDF file
  Given a Media resource on a published `.pdf` with a text layer
  When the resource is resolved
  Then the `## File content` section holds the PDF's text

AC3: Plain text, Markdown and CSV
  Given a Media resource on a `.txt`, `.md` or `.csv` file
  When the resource is resolved
  Then the `## File content` section holds the file's text

AC4: Package handler
  Given a package registers a file handler for `application/x-custom`
  And a Media resource points at a file of that type
  When the resource is resolved
  Then the `## File content` section holds that handler's text

**Sad path**

AC5: No read permission
  Given the acting user can't read the media item
  When the resource is resolved
  Then it resolves to nothing, as today

AC6: Audio file
  Given a Media resource on an `.mp3`
  When the resource is resolved
  Then it sends the item's details with no `## File content` section

AC7: Type with no handler
  Given a Media resource on a `.zip`
  When the resource is resolved
  Then it sends the item's details with no `## File content` section

## MT2: Stored text stays in step with the file

As a context builder,
I want the agent to get the current file's text without me doing anything,
so that a replaced playbook doesn't leave the agent reading the old one.

**Happy path**

AC1: Read once
  Given a file was read and stored
  When the resource is resolved again with the same file path and size
  Then no file is read

AC2: File replaced
  Given a file was read and stored
  When the media item's file path changes and the resource is resolved
  Then the new file is read and its text replaces the stored text

AC3: Same path, new size
  Given a file was read and stored
  When the media item's byte size changes and the resource is resolved
  Then the file is read again

AC4: Better extractor
  Given a row stored by an older extractor version
  When the resource is resolved
  Then the file is read again and the row carries the current version

AC5: Media deleted
  Given a file was read and stored
  When the media item is deleted
  Then its stored row is removed

**Sad path**

(Unsupported types are covered by MT1 AC7: nothing is stored for them.)

## MT3: Big, damaged and scanned files fail safely

As a context builder,
I want a file the system can't read to fall back to its details with a clear line,
so that a bad file never breaks a chat.

**Sad path**

AC1: Too large
  Given a file over `MaxFileSizeBytes`
  When the resource is resolved
  Then the file is not read

AC2: Too large line
  Given a file over `MaxFileSizeBytes`
  When the resource is resolved
  Then the details end with "This file is too large to read."

AC3: Very long text
  Given a file whose text is over `MaxStoredCharacters`
  When it is read
  Then the stored text stops at the limit and ends with "[Text cut at 2,000,000 characters.]"

AC4: Damaged file
  Given a damaged or password-protected PDF
  When the resource is resolved
  Then it sends the details only

AC5: Damaged file stored
  Given a damaged or password-protected PDF
  When the resource is resolved
  Then status `failed` is stored

AC6: Damaged file logged once
  Given a damaged file already stored as `failed`
  When the resource is resolved again with the same file
  Then no new warning is logged

AC7: Scanned PDF
  Given a PDF with no text layer
  When the resource is resolved
  Then the details end with "No text found in this file."

## MT4: PDF text keeps its pages

As a context builder,
I want PDF text to keep its lines and pages,
so that tables stay readable and the agent can say which page something came from.

**Happy path**

AC1: Lines kept
  Given a PDF page with a heading, paragraphs and a two-column table
  When it is read
  Then each line of the page is its own line in the text and table rows stay on one line

AC2: Page lines
  Given a three-page PDF
  When it is read
  Then pages two and three start with `--- Page 2 ---` and `--- Page 3 ---`

AC3: Page count
  Given a three-page PDF
  When it is read
  Then the stored row's page count is 3

## MT5: A large Always resource is cut with a pointer

As a context builder,
I want an oversized Always resource to send only its start,
so that one big file can't fill every request.

**Happy path**

AC1: Under the limit
  Given an Always resource of 19,000 characters
  When the context is built
  Then the whole resource is sent

AC2: Over the limit
  Given an Always resource of 112,000 characters
  When the context is built
  Then the text sent ends at the last line break before 20,000 characters

AC3: Pointer note
  Given an Always resource cut at N of M characters
  When the context is built
  Then the cut text is followed by "[Showing the first N of M characters. Call get_context_resource
  with ID `<id>` and offset N to read on.]"

AC4: Any resource type
  Given a Text resource of 30,000 characters set to Always
  When the context is built
  Then it is cut the same way

## MT6: The agent reads a resource in pages

As an agent working for an editor,
I want to read a large resource a page at a time,
so that I only spend context on the parts I need.

**Happy path**

AC1: First page by default
  Given an On-Demand resource of 50,000 characters
  When `get_context_resource` is called with only its ID
  Then it returns the text up to the last line break before 20,000 characters

AC2: Paging fields
  Given the call in AC1
  When it returns
  Then the result carries `totalCharacters` 50,000, `offset` 0 and the `nextOffset` where the
  page ended

AC3: Next page
  Given a `nextOffset` from an earlier call
  When `get_context_resource` is called with that offset
  Then it returns the text from that point

AC4: Last page
  Given an offset whose page reaches the end
  When `get_context_resource` is called
  Then `nextOffset` is null

AC5: Capped Always resource
  Given an Always resource cut by MT5
  When `get_context_resource` is called with its ID and offset
  Then it returns that part of the resource

AC6: Small resource unchanged
  Given an On-Demand resource of 3,000 characters
  When `get_context_resource` is called with only its ID
  Then it returns the whole resource, as today

**Sad path**

AC7: Offset past the end
  Given a resource of 50,000 characters
  When `get_context_resource` is called with offset 60,000
  Then it returns `success: false` with an error giving the resource's length

AC8: Page size clamped
  Given `FetchPageMaxCharacters` is 50,000
  When `get_context_resource` is called with `maxCharacters` 200,000
  Then it returns at most 50,000 characters

## MT15: The agent jumps to a section

As an agent working for an editor,
I want a contents list for a long resource,
so that I can go straight to the part I need instead of reading from the start.

**Happy path**

AC1: Contents on the first read
  Given an On-Demand resource longer than one page whose text has Markdown headings
  When `get_context_resource` is called with only its ID
  Then the result carries `sections`, each with a title, a level and the offset where it starts

AC2: Jump to a section
  Given a section's offset from AC1
  When `get_context_resource` is called with that offset
  Then the text returned starts with that section's heading

AC3: PDF bookmarks become sections
  Given a PDF with bookmarks
  When its text is read
  Then each bookmark is a Markdown heading at the top of its page, so AC1 lists it

AC4: Word headings become sections
  Given a Word file whose headings use heading styles
  When it is used as a resource
  Then AC1 lists those headings

**Sad path**

AC5: No contents when there's nothing to list
  Given a resource that fits in one page, or has no headings, or the call has an offset
  When `get_context_resource` is called
  Then `sections` is left out

AC6: Long contents are capped
  Given a resource with more headings than the cap
  When `get_context_resource` is called with only its ID
  Then `sections` keeps the top levels and stays within the cap

## MT7: Copilot reads the open media file within the limit

As an editor chatting in Copilot with a media item open,
I want the agent to read the file without flooding the chat,
so that large files still work as open context.

**Happy path**

AC1: Read through the service
  Given an open media item whose file was already read
  When a Copilot turn runs
  Then its file text comes from the stored row with no file read

AC2: Cut to the limit
  Given an open media item with 80,000 characters of text
  When a Copilot turn runs
  Then the file content stops at the limit and ends with "[Showing the first N of M characters.]"

**Sad path**

AC3: No web request
  Given a serialized media entity used outside a web request
  When it is formatted
  Then only the details are sent, as today

## MT8: Chat PDFs go to the model as it can read them

As an editor attaching a PDF in chat,
I want the model to get the PDF itself when it can read it, and its text when it can't,
so that the PDF works on every AI service.

**Happy path**

AC1: Model reads PDFs
  Given a chat model whose capability declares `input.pdf` true
  When a message with a PDF attachment is sent
  Then the request carries the PDF unchanged

AC2: Model doesn't read PDFs
  Given a chat model whose capability declares `input.pdf` false
  When a message with a PDF attachment is sent
  Then the PDF is replaced by `[File: <name>]` and its text

AC3: Not declared
  Given a chat model whose capability doesn't declare `input.pdf`
  When a message with a PDF attachment is sent
  Then the PDF is replaced by `[File: <name>]` and its text

**Sad path**

AC4: No text in the PDF
  Given a chat model without PDF support and a scanned PDF
  When the message is sent
  Then the PDF is replaced by `[File: <name>]` and "No text could be read from this PDF."

AC5: Disallowed extension
  Given the CMS doesn't allow `.pdf` uploads
  When a message with a PDF attachment is sent
  Then the attachment is dropped, as today

AC6: Chat cap for every handler
  Given a file handler returns 150,000 characters for a chat attachment
  When the message is sent
  Then the text stops at 100,000 characters and ends with "[Content truncated due to size limits]"

## MT9: Providers say which models read PDFs

As a site admin choosing a model,
I want each provider to say which of its models read PDFs,
so that PDFs go to those models as PDFs without me configuring anything.

**Happy path**

AC1: Anthropic
  Given an Anthropic chat model that reads PDFs
  When its input support is asked for
  Then it declares `input.pdf` true

AC2: OpenAI
  Given an OpenAI chat model that reads PDFs
  When its input support is asked for
  Then it declares `input.pdf` true

AC3: Google
  Given a Google chat model that reads PDFs
  When its input support is asked for
  Then it declares `input.pdf` true

AC4: Model list
  Given a provider that declares `input.pdf` for a model
  When the model list is fetched
  Then that model's metadata carries `input.pdf`

## MT10: The modal shows how big a resource is

As a context builder,
I want to see how much text a resource gives the AI before I save it,
so that I can choose how it's sent knowing the cost.

**Happy path**

AC1: Measure endpoint
  Given a Media resource's settings pointing at a readable 42-page PDF
  When `POST /context-resource-types/media/measure` is called
  Then it returns 200 with `characters`, `words`, `status` `ok`, a `detail` naming the file and
  page count, and `alwaysLimitCharacters`

AC2: Size row
  Given the modal is open on a Media resource with a readable file
  When the size check returns
  Then the Size row shows "About N words" and the detail line

AC3: Measuring
  Given the modal has just opened
  When the size check hasn't returned yet
  Then the Size row shows "Measuring…"

AC4: Re-check on change
  Given the modal is open
  When the settings change
  Then the size is checked again 500 ms after the last change

AC5: Warm-up
  Given a file that has never been read
  When the size check runs
  Then the file's text is stored

AC6: Every resource type
  Given a Text resource in the modal
  When the size check returns
  Then the Size row shows "About N words"

**Sad path**

AC7: No file picked
  Given a Media resource with no file picked
  When the modal shows the Size row
  Then it shows "Pick a file to see its size"

AC8: Can't read the file
  Given the acting user can't read the picked media
  When the measure endpoint is called
  Then it returns status `unavailable` with no counts

AC9: Can't read the file, in the modal
  Given the size check returned `unavailable`
  When the Size row renders
  Then it shows "You can't read this file"

AC10: Unknown or internal type
  Given a resource type id that doesn't exist or is internal
  When the measure endpoint is called
  Then it returns 404

## MT11: A new resource starts with its type's default mode

As a context builder,
I want new file resources to start as On-Demand,
so that I don't fill every request by accident.

**Happy path**

AC1: Media default
  Given the resource type list
  When it is fetched
  Then the Media type's `defaultInjectionMode` is `OnDemand`

AC2: Other types unchanged
  Given the resource type list
  When it is fetched
  Then every other built-in type's `defaultInjectionMode` is `Always`

AC3: Modal uses it
  Given the modal is opened to add a Media resource
  When it renders
  Then Injection Mode is On-Demand

(Editing a resource keeps its saved mode; that's today's behaviour and needs no new code.)

## MT12: On-Demand resources need a description

As a context builder,
I want to be told to describe an On-Demand resource,
so that the agent knows when to read it.

**Sad path**

AC1: Add disabled
  Given Injection Mode is On-Demand and the description is empty
  When the modal renders
  Then Add is disabled

AC2: Error shown
  Given Injection Mode is On-Demand and the description is empty
  When the description has been touched
  Then it shows "Add a description so the AI knows when to read this."

**Happy path**

AC3: Always needs none
  Given Injection Mode is Always and the description is empty
  When the modal renders
  Then Add is enabled

## MT13: A warning when Always is too big

As a context builder,
I want a warning when an Always resource is over the limit,
so that I know only its start will be sent.

**Happy path**

AC1: Warning shown
  Given Injection Mode is Always and the measured size is over `alwaysLimitCharacters`
  When the size check returns
  Then the warning shows under Injection Mode

AC2: No warning on demand
  Given the same resource set to On-Demand
  When the size check returns
  Then no warning shows

## MT14: It works on every active line and beside ExaminePDF

As a site developer on Umbraco 17, 18 or 19,
I want the same behaviour on my version, alongside Umbraco's PDF search,
so that upgrading or adding packages doesn't break PDF reading.

**Happy path**

AC1: Same migration everywhere
  Given v17, v18 and v19
  When their migrations are listed
  Then each has `UmbracoAI_AddMediaText` with the same migration id

AC2: Beside ExaminePDF
  Given a site with Umbraco.AI and Umbraco.ExaminePDF installed
  When packages restore
  Then it restores with no PdfPig conflict

AC3: Both read PDFs
  Given that site
  When a PDF is uploaded
  Then ExaminePDF indexes it and a Media resource on it sends its text
