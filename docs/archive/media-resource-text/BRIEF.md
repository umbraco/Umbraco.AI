# Brief: Media resources that read the file

People who set up AI contexts can point a resource at a media file, but the AI only gets the
file's name, link and properties, never what the file says. A playbook uploaded as a PDF or Word
file has to be pasted in as text instead. Separately, a PDF attached in chat is lost on any AI
service that can't read PDFs itself.

## Who it's for
- People who build contexts and resources: site admins, AI implementers, and anyone adding
  their own resources in "Your AI".
- Editors who chat benefit from better answers, but don't set anything up.

## Why now
- A team member asked for a "file resource" so a marketing playbook can be dropped in once,
  not pasted as text (agent memory talk, 08-12-2026).
- The pieces to read files already exist in Umbraco.AI but aren't connected to contexts.

## Done when
- Someone picks a Word file or PDF as a Media resource, and the agent answers questions from
  what the file says.
- A large file doesn't fill the AI's context window: a 100-page PDF set to load on demand adds
  only its name and description to each request until the agent asks for it. The person setting it up sees
  how big the file is before choosing to send it on every request.
- The agent can read a large file in pieces, not all at once.
- When a file changes, the AI gets the new text without anyone doing anything.
- A PDF attached in chat works on an AI service that can't read PDFs. A service that can read
  PDFs still gets the PDF itself.
- A site with Umbraco.ExaminePDF installed still restores and still indexes PDFs.

## Must work with
- Umbraco.AI v17, v18 and v19, shipped on all three lines together.
- SQL Server and SQLite.
- Umbraco.ExaminePDF on the same site (17.0.0 needs PdfPig `>= 0.1.12`, 18.0.1 needs `>= 0.1.14`).
- Every AI provider package, including those that never say whether a model reads PDFs.
- The acting user's media permissions. The AI never sees text from a file that user can't read.

## Unknowns
- What size counts as too big to send on every request.
- How good PdfPig's text is on real PDFs: plain word joining versus its layout-aware readers.
- Which provider packages can say, model by model, whether a model reads PDFs, and which have
  to stay silent.
- Whether Microsoft's `Microsoft.Extensions.DocumentExtraction` (in dotnet/extensions) is
  becoming the standard way to read whole documents. Check before designing.
- How long the first read of a very large file takes, and whether it can happen during a chat
  request.
- Whether personal resources in "Your AI" offer the Media resource type today.

## Not doing
- **Retrying a chat call with text after a provider rejects a PDF.** Ruled out 16-12-2026. A
  model's declaration, plus "not declared means text", is the whole rule.
- **Searching inside big files** (splitting into chunks, fetching only matching parts). The
  agent reads a file in pieces instead. A later feature, possibly through Umbraco.AI.Search.
- **Scanned PDFs.** A PDF with no text layer gives no text. Sending it to an AI service to read
  once is a later idea.
- **File text inside Content resources, and old `.doc`, `.xls` and `.ppt` files.** Only the
  Media resource reads files.
- **Splitting the release.** Everything under "Done when", PDF included, ships together.

## What would kill it
- PdfPig can't sit beside Umbraco.ExaminePDF on a real site without breaking restore or PDF
  search.
