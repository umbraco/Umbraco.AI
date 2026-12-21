# Deploy keeps every context from a multiple AI Context Picker

Branch `v17/topic/deploy-context-picker-multiple`, cut from `v17/dev`. Port of #893
(`v18/topic/deploy-context-picker-multiple`). Source: tracker issue #891.

## Problem

When an AI Context Picker data type has "Allow Multiple" on, Umbraco.AI.Deploy drops the
property's value on a content transfer. The transfer reports success, nothing is logged, and
the property is empty on the target. Single-pick data types work.

## Repro

1. Umbraco with Umbraco Deploy, Umbraco.AI and Umbraco.AI.Deploy installed.
2. Create two AI contexts and deploy them to the target.
3. Make an AI Context Picker data type with "Allow Multiple" on, add it to a document type,
   deploy the schema.
4. Pick both contexts on a document, save and publish, transfer it.
5. Expected: both contexts set on the target, same order, each declared as a dependency.
   Actual: the property is empty.

As a test: `ToArtifactAsync` on `["<guid1>","<guid2>"]` returns `null` and adds no
dependency, so the round trip through `FromArtifactAsync` loses the value.

## Cause

- `Umbraco.AI.Deploy/src/Umbraco.AI.Deploy/Connectors/ValueConnectors/UmbracoAIContextPickerValueConnector.cs:25-35`:
  `ToArtifactAsync` reads the value with `value as string` and `Guid.TryParse`, and returns
  `null` otherwise. A multiple-pick value is a JSON array of GUIDs, so the parse fails.
- Same file, `FromArtifactAsync` (lines 58-68): accepts one UDI or one GUID only.
- Same cause elsewhere: none found. It's the only value connector in Umbraco.AI.Deploy. #802
  fixed the same single-versus-multiple gap in the published-value converter, a different
  class.

## Approach

Teach both methods to read a JSON array as well as a single value. `ToArtifactAsync` accepts
a single GUID string (unchanged), a JSON array as a string, or a JSON node (`JsonArray`),
adds one Match dependency per context in order, and returns a JSON array of UDI strings.
`FromArtifactAsync` accepts a single UDI or GUID (unchanged) or a JSON array of UDIs (or
GUIDs), and returns a JSON array of GUID strings, the format the picker stores. The array
shape is kept on output even for one item, so the stored format matches what the picker
wrote. This keeps the fix in the connector, the layer that converts the value, rather than
changing what the picker stores.

## Tasks

- [x] Read and write JSON arrays in `UmbracoAIContextPickerValueConnector` (both directions,
  one Match dependency per context, order kept) and add unit tests in
  `Umbraco.AI.Deploy/tests/Umbraco.AI.Deploy.Tests.Unit/Connectors/ValueConnectors/` for
  single, multiple, empty and legacy-GUID values in both directions

## Out of scope

- Changing what the AI Context Picker stores.
- Live verification through a real Deploy transfer (the demo site has no Umbraco Deploy).

## Decisions

Choices made during the build that this file left open. Dated, with who decided.

- 21-12-2026: A string starting with [ is parsed as a JSON array; malformed JSON falls back to single-value handling (change-build, task 1, agent)
- 21-12-2026: Block-nested pickers arrive as List<string> or JsonElement, so both are read as arrays (change-build, task 1, agent, from reviewer)

## Follow-ups

## Log

Source PR (v18): https://github.com/umbraco/Umbraco.AI/pull/893

Demo site: none used. Umbraco Deploy isn't installed on the demo site, so the fix is
verified by unit tests through the connector's public methods.

- Task 1: `895ddded8`. dotnet build + test on Umbraco.AI.Deploy.slnx: 110 passed, 0 failed (new tests red before fix, green after); format clean. Not verified end to end: no Umbraco Deploy on the demo site
- v17 port: cherry-pick of `895ddded8` applied clean. dotnet build + test on Umbraco.AI.Deploy.slnx: 110 passed, 0 failed; format clean. Not verified end to end: no Umbraco Deploy on the demo site
