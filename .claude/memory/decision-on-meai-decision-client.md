---
name: decision-on-meai-decision-client
description: Decision is built on M.E.AI's experimental IDecisionClient (MEAI001); our pipeline wraps it, and provider ArgumentException means a bad request shape
type: decision
---

The Decision capability uses Microsoft.Extensions.AI's `IDecisionClient` and its question/answer
types (M.E.AI 11.1+, on every active line). Umbraco only adds the pipeline around it
(`AIDecisionClientFactory`: validating → scope → tracking → error classifying → provider) and
keeps its own remaining Decision types under `[Experimental(UMBRACOAI_DECISION)]`.

- M.E.AI marks these types experimental (`MEAI001`). Each file that uses them disables the
  warning with the note "M.E.AI's decision types are experimental". Keep both markers until
  Microsoft drops theirs.
- `AIErrorClassifyingDecisionClient` maps a provider `ArgumentException` to `InvalidRequest`,
  keeping the provider's message, unlike the other `AIErrorClassifying*` clients. A
  `NotSupportedException` maps to `InvalidRequest` only when the request carries non-text
  content (a text-only provider refusing images).
- An empty decision state stays allowed in Core: TypeSafe answers from the question text, and
  providers that can't reject it themselves.

**Why:** a thin wrapper over M.E.AI (the project's philosophy) lets any M.E.AI decision client
plug in, and lets OpenAI be a second provider with image input. The error mapping came from a
live smoke where an empty OpenAI ask surfaced as "unexpected error".
**How to apply:** add a Decision provider as an `IDecisionClient`, not a new Umbraco interface.
Don't add Core-wide request validation that a provider can do itself. When M.E.AI ships a new
minor, check whether the decision types changed, since our range accepts any 11.x.
