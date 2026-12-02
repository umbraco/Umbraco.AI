# Read culture-variant content in the requested culture

Branch `v18/topic/culture-variant-read-814`, cut from `v18/dev`. Source: tracker issue #814
(split from #809).

## Problem

When an AI tool reads a culture-variant page in a non-default culture, some values come back in
the default language. A property whose value converter picks its language from
`IVariationContextAccessor` returns the default-language value, and the page's name, URL and
breadcrumb do too. The model then reads or rewrites the wrong language.

## Repro

1. On the demo site, have two languages (e.g. en-US default, da-DK) and a culture-variant page
   with different names and values per culture.
2. Add a property whose value converter returns `IVariationContextAccessor.VariationContext.Culture`
   (or a value picked by it).
3. Call `get_umbraco_content` or `get_content_by_route` with `culture: "da-DK"`.
4. Expected: every value, the name, URL and breadcrumb are the da-DK ones. Actual: the converter
   value, name, URL and breadcrumb are the en-US ones.

## Cause

`property.GetValue(culture)` passes the culture to the property, but converters, `IPublishedContent.Name`
(`PublishedContentBase.Name => this.Name(_variationContextAccessor)`) and `Url()` read the ambient
variation context, which is never set to the requested culture.

- `Umbraco.AI/src/Umbraco.AI.Core/Tools/Umbraco/ContentToolHelpers.cs`: `BuildContentItem(IPublishedContent, culture)`
  builds properties (`PropertyValueFormatter.ExtractProperties`), name, URL, parent name and breadcrumb
  without setting the context. Reached from `GetContentByRouteTool` and `GetUmbracoContentTool`
  (through `BuildEnrichedContentItem`). Fixed here.
- Same cause: `Umbraco.AI.Search/src/Umbraco.AI.Search.Core/Tools/SemanticSearchTool.cs` builds result
  name, URL and path without setting the context when a culture filter is given. Fixed here.
- Not affected: the draft/fallback paths (raw stored values plus `GetCultureName(culture)`),
  `ContentResourceType` and the children/search tools (no culture is passed).

## Approach

Set the variation context to `new VariationContext(culture, original?.Segment)` while building the
item, and restore the original in a `finally`, as the CMS does in `PublishedValueFallback` and
`BlockPropertyValueCreatorBase`. Only when a culture is given; with no culture the ambient context is
left alone. In Core, `BuildContentItem(IPublishedContent, ...)` and `BuildEnrichedContentItem` take an
`IVariationContextAccessor`, and the two tools get it by injection: a new public constructor each, the
current one kept as an `[Obsolete("Use the constructor that accepts an IVariationContextAccessor. Will be removed in v20.")]`
proxy resolving it via `StaticServiceProvider`. `SemanticSearchTool` does the same with its own inline
try/finally, since Search can't see Core internals and shouldn't depend on a new Core helper.
Injection over a service locator inside the static helper, so the behaviour is testable and follows the
repo's rule for new dependencies.

## Tasks

- [ ] Core: set and restore the variation context in `ContentToolHelpers` for the published path;
      inject `IVariationContextAccessor` into `GetUmbracoContentTool` and `GetContentByRouteTool`
      (old constructors become obsolete proxies); regression tests with a property whose value reads
      the accessor, plus a test that the original context is restored.
- [ ] Search: same for `SemanticSearchTool` result name/URL/path when a culture is given; obsolete
      proxy for the current constructor; a regression test.

## Out of scope

- `ContentResourceType` and other callers that pass no culture.
- Raw/draft read paths, which don't use converters.
- Porting to v17 and v19 (a later `change-backport`).

## Decisions

Choices made during the build that this file left open. Dated, with who decided.

- 01-12-2026: Inject the accessor with obsolete-proxy constructors rather than a service locator in the helper (user, route A)
- 01-12-2026: Fold the `SemanticSearchTool` sibling into this change (user)
- 01-12-2026: An empty or whitespace culture counts as no culture (change-build, review, agent)
- 01-12-2026: Kept a no-accessor `BuildContentItem(IPublishedContent)` for `ContentResourceType` and `MediaResourceType` (change-build, task 1, agent)

## Follow-ups

- Port to v17 and v19 (`change-backport`).

## Log

Demo site: https://127.0.0.1:44306 (worktree), `dotnet run --launch-profile DemoSite`; throwaway seed `Composers/TEMP_Culture814.cs` (da-DK, culture-variant page, converter echoing the variation context culture)

- Tasks 1-2 (uncommitted): new regression tests fail without the fix, pass with it; Core unit 2506/2506, Search unit 52/52; format clean. Live via Copilot `get_umbraco_content`: da-DK gives "Kulturtest DA" and `da-DK|hello-da`, en-US gives "Culture test EN" and `en-US|hello-en`. Review PASS after format, empty-culture, stale-comment and test-isolation fixes.
