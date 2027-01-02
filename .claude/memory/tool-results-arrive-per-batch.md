---
name: tool-results-arrive-per-batch
description: FunctionInvokingChatClient yields tool results only after every call in the batch finished; to keep a finished result, hook the FunctionInvoker
type: gotcha
---

When a model asks for several tools in one turn, `FunctionInvokingChatClient` hands on their results
only once all of them have finished. Code that records results from the response stream loses the
finished ones if the run is stopped during the batch.

**Why:** found in review of the collaborative-conversations interrupted-run save: a finished call was
stored as "Aborted", so the model could repeat a change it had already made.

**How to apply:** to see each result as its call finishes, wrap `FunctionInvoker` (see
`AIRunRecorderChatMiddleware`), and test with two calls in one turn.
