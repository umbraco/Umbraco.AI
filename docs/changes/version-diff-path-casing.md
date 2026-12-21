# Version diff paths use one casing

Branch `v18/topic/version-diff-path-casing`, cut from `v18/dev`. Source: tracker issue #849.

## Problem

Version history diffs mix two casings in `AIValueChange.Path`, sometimes in the same diff.
Fields the adapters compare by hand are PascalCase (`Context.Name`, `Settings.Temperature`).
Nested settings compared through `AIJsonComparer` come out camelCase (`Settings.apiKey`,
`Resources[x].Settings.text`). The version diff view shows the path as is.

## Repro

1. Call `AIJsonComparer.CompareObjects` with two settings objects that differ in one nested
   property, base path `Settings` (this is what the connection adapter does).
2. Expected: `Settings.ApiKey`. Actual: `Settings.apiKey`.

Through the backoffice: edit a connection's API key or a context resource's settings, save,
open the version history and compare the two versions.

## Cause

- `Umbraco.AI/src/Umbraco.AI.Core/Versioning/AIJsonComparer.cs`, `CompareObjects(JsonElement...)`:
  builds `{path}.{name}` from the serialized JSON names, and the serializer uses
  `Constants.DefaultJsonSerializerOptions` (camelCase properties and dictionary keys).
- Same cause, same fix: every caller of the comparer (connection settings, context resource
  settings). The profile, prompt and test adapters only write PascalCase paths by hand.

Nothing reads `Path` back: diffs are computed on read from snapshots, the frontend only
displays it, and the connection adapter's sensitive-field check is case-insensitive.

## Approach

While walking the two JSON trees, `AIJsonComparer` also walks the serializer's type info for
the compared CLR type. An object property's segment is its CLR member name (so a
`[JsonPropertyName]` rename still shows the C# name, like the hand-written paths). A
dictionary key segment is kept exactly as serialized, because keys are data (GUID-keyed
permissions, aliases). Where the type isn't known (an `object` or `JsonElement` value, such
as settings loaded from the database), each segment gets its first letter upper-cased. This
was picked over a plain "upper-case every segment" rule so typed dictionaries keep their keys.

## Tasks

- [ ] PascalCase property segments in `AIJsonComparer`, keep dictionary keys, and add unit
  tests (nested object, `[JsonPropertyName]`, typed dictionary, untyped `JsonElement`,
  sensitive masking still applies)

## Out of scope

- Changing hand-written paths in any adapter.
- How arrays are diffed (still one `[n items]` change per array).

## Decisions

## Follow-ups

## Log
