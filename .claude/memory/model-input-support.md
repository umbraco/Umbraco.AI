---
name: model-input-support
description: providers declare per-model native file input (PDF) via GetInputSupport; undeclared means the file goes as extracted text
type: decision
---

Chat capabilities declare which models read a file type natively through `GetInputSupport`
(`AIModelInputSupport.Pdf`). `DeclaredInputChatClient` sends a PDF as-is only to a declaring
model; everything else gets the extracted text. Anthropic reads the API's `pdf_input` with an id
pattern fallback; OpenAI and Google use id patterns.

**Why:** sending a PDF to a model that can't read it fails or is ignored; text always works.
**How to apply:** a new provider (or new model family) declares PDF support only when the model
really reads PDFs; with no declaration it still works, as text.
