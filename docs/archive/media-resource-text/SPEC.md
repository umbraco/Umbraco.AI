# Spec: Media resources that read the file

> [!IMPORTANT]
> **4 guesses need your OK.**
>
> 1. **An Always resource is cut at 20,000 characters** (about 3,300 words, about 5,000
>    tokens). Above that it sends the start and a note telling the agent how to read on.\
>    *If not:* name a different limit. It's a setting either way.
> 2. **The agent reads 20,000 characters per `get_context_resource` call by default, up to
>    50,000 if it asks.**\
>    *If not:* larger pages mean fewer calls but more context per call.
> 3. **Files over 50 MB aren't read, and stored text stops at 2,000,000 characters** (about 600
>    pages). Protects memory during a read and the database.\
>    *If not:* name other limits. Both are settings.
> 4. **A file is read in under 5 seconds for a 100-page text PDF,** on first use only. Later
>    uses read the cache.\
>    *If not:* the first read needs to move off the request.

## Endpoints

Base path: `/umbraco/ai/management/api/v1/context-resource-types`

**`POST /{id}/measure`** takes `{ "settings": { … } }`, the resource's settings as the modal holds
them. Policy: backoffice access, the same as the other resource type endpoints.

- **200** `{ "characters": 112350, "words": 18412, "status": "ok", "detail": "Read from Marketing-Playbook-2026.pdf, 42 pages.", "alwaysLimitCharacters": 20000 }`
  - `status` is one of `ok`, `empty`, `unsupported`, `unavailable`, `tooLarge`, `failed`.
  - `characters` and `words` are what the AI would get: the formatted resource, not the raw
    file. `words` counts runs of non-space characters.
- **400** the settings don't fit the resource type's settings model.
- **404** no such resource type, or an internal one.

**`GET /{id}`** and **`GET /`** (existing) add `"defaultInjectionMode": "Always" | "OnDemand"`.

## Settings

```json
{
  "Umbraco": {
    "AI": {
      "MediaText": {
        "MaxFileSizeBytes": 52428800,
        "MaxStoredCharacters": 2000000
      },
      "Contexts": {
        "InjectedResourceMaxCharacters": 20000,
        "FetchPageCharacters": 20000,
        "FetchPageMaxCharacters": 50000
      }
    }
  }
}
```

## Rules

**Reading media files**

- **R1** A Media resource on a readable file sends the item's details as today, then a
  `## File content` section with the file's text.
- **R2** Readable files: `.txt`, `.md`, `.csv`, `.docx`, `.xlsx`, `.pptx` and `.pdf`, plus any
  type a package's file handler accepts.
- **R3** Audio files and file types with no handler send the details only. Nothing is stored for
  them.
- **R4** A user who can't read the media item gets nothing from the resource, as today. The size
  check returns `unavailable` and no counts.
- **R5** A file is read once. Later uses read the stored text, until the item's file path or
  byte size changes, or Core's extractor version goes up. Then the next use reads it again.
- **R6** Deleting a media item removes its stored text.
- **R7** A file over `MaxFileSizeBytes` isn't read. Status `tooLarge`; the details are sent with
  the line "This file is too large to read."
- **R8** Text over `MaxStoredCharacters` is stored up to the limit, ending with
  "[Text cut at 2,000,000 characters.]"
- **R9** A file that can't be read (damaged, password protected) stores status `failed`, sends
  the details only, and logs one warning. It is tried again only when R5 says to.
- **R10** A PDF with no text (a scan) stores status `empty`. The details are sent with the line
  "No text found in this file."
- **R11** PDF text keeps each page's line breaks and starts every page after the first with a
  `--- Page N ---` line.

**Keeping the context small**

- **R12** A new resource starts with its type's default injection mode. Media defaults to
  On-Demand. Every other built-in type stays Always.
- **R13** An Always resource whose formatted text is over `InjectedResourceMaxCharacters`
  sends text up to the last line break before the limit, then:
  "[Showing the first N of M characters. Call get_context_resource with ID `<id>` and offset N
  to read on.]" This applies to every resource type.
- **R14** `get_context_resource` finds On-Demand resources and Always resources cut by R13.
- **R15** `get_context_resource` takes optional `offset` (default 0) and `maxCharacters`
  (default `FetchPageCharacters`, clamped to `FetchPageMaxCharacters`). It cuts at the last
  line break inside the window when there is one.
- **R16** Its result adds `totalCharacters`, `offset` and `nextOffset`. `nextOffset` is null on
  the last page. An offset past the end returns `success: false` with an error saying the
  resource's length.
- **R17** A call with only `resourceId` behaves as today for resources under one page.
- **R18** When a media item is the open entity in Copilot, its file text is cut to
  `InjectedResourceMaxCharacters` with "[Showing the first N of M characters.]" Outside a web
  request it sends the details only, as today.

**Chat attachments**

- **R19** A PDF attached in chat goes to the model as a PDF when the model's capability
  declares `input.pdf` true for that model.
- **R20** When it declares false or nothing, the PDF is replaced by `[File: <name>]` and its
  text, or `[File: <name>]` and "No text could be read from this PDF." when it has none.
- **R21** Any file handler's text in chat is cut at 100,000 characters with
  "[Content truncated due to size limits]", as built-in handlers do today.
- **R22** A PDF with an extension the CMS doesn't allow for upload is dropped, as today.
- **R23** Anthropic, OpenAI and Google declare `input.pdf` true for their PDF-capable models.
  Their model lists show it in each model's metadata.

## Resource modal: adding or editing a Media resource

Opens from "Add resource" or a resource's edit action, wherever a resource list appears: the
context editor, Copilot Workspace projects, a conversation's context panel and "Your AI".

![Media resource on demand](./mockups/resource-options-media.png)

[Mockup source](./mockups/resource-options-media.html)

**Set to Always, too big:**

![Media resource set to Always, over the limit](./mockups/resource-options-media-always.png)

[Mockup source](./mockups/resource-options-media-always.html)

**No text found, description missing:**

![Media resource with no text](./mockups/resource-options-media-unreadable.png)

[Mockup source](./mockups/resource-options-media-unreadable.html)

| When | The modal |
|---|---|
| Opens | Size shows "Measuring…" until the size check returns |
| Settings change | Size is checked again 500 ms after the last change |
| No file picked | Size shows "Pick a file to see its size" |
| Size check fails | Size shows "Size unknown"; Add still works |
| On-Demand, no description | Add is disabled; the description shows its error once touched or on Add |
| Always, over the limit | Warning under Injection Mode, as in the second mockup |
| Status `unavailable` | Size shows "You can't read this file" |
| Status `tooLarge` | Size shows "Too large to read (over 50 MB)" |

- The size row appears for every resource type, with only "About N words" for types that have
  no file.
- The first size check is the warm-up: it reads and stores the file, so the first chat doesn't.
- Editing an existing resource keeps its saved injection mode.

## Targets

- A use of an already-read file makes one database query and no file read.
- First read: see guess 4.
- The size row and warning are plain text and a standard validation message, so screen readers
  read them with their property.
- No change to request size for any existing resource under 20,000 characters.
