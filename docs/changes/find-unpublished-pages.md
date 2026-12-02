# Let the AI find unpublished pages

Branch `v19/topic/find-unpublished-pages`, cut from `v19/dev`. Source: tracker issue #832.
Port of the v18 change (#833) to v19.

## Problem

The AI's search and tree tools only see published pages. A draft page, at the root or
anywhere else, never shows up, so the AI tells the editor the page doesn't exist. The
backoffice search finds the same drafts, and `get_umbraco_content` can read them, but only
when the AI already knows the page's key.

This is a fix with new behavior (drafts in results, root listing), so it belongs in a minor
release.

## Repro

1. Log in to the backoffice as admin, create a page at the root, save it, don't publish.
2. In Copilot (Anthropic profile), ask "find the page called <name>" or "list the pages at
   the root".
3. Expected: the AI finds the draft. Actual: it says no such page exists.

Unit test form: `search_umbraco`, `get_umbraco_content_children` and `get_content_tree_path`
given a draft page return nothing today.

## Cause

Every finding tool reads the published cache, which holds only published pages.

- `Umbraco.AI/src/Umbraco.AI.Core/Tools/Umbraco/SearchUmbracoTool.cs:126`: searches the
  `ExternalIndex` (published only), then `:290-297` drops any hit not in the published cache.
- `GetUmbracoContentChildrenTool.cs:85,92`: parent and children come from the published
  cache. `ParentKey` is required, so root pages can't be listed at all.
- `GetContentTreePathTool.cs:78`: item, ancestors and siblings come from the published cache.
- Related, not the same cause: `Umbraco.AI.Search/src/Umbraco.AI.Search.Core/Tools/SemanticSearchTool.cs:234-241`
  drops any vector hit with no published copy, but the vector index is registered with
  `IPublishedContentChangeStrategy` (`UmbracoAISearchComposer.cs:56`), so drafts are never in
  it. A draft fallback in the tool would never fire. Indexing drafts is a bigger change
  (embedding cost, re-index): a follow-up.
- Same cause, kept on purpose: `GetContentByRouteTool` resolves a public URL, and only
  published pages have one.

## Approach

Make the finding tools read what the backoffice tree and search read. Children and tree path
use `IEntityService` / `IDocumentNavigationQueryService` (drafts included, trash excluded),
and `get_umbraco_content_children` lists root pages when `ParentKey` is left out. Search
reads the `InternalIndex`, as the backoffice search does, with trashed items excluded.
Semantic search only says that it covers published pages and points to `search_umbraco`
for drafts. Every result says
whether it's published, and has a URL only when it has one. Access stays as it is: the
`CanBrowseTree` gate, `IUmbracoReadAuthorizer.CanSeeContentInTreeAsync` on every result, and
user start nodes are always honored (never `ignoreUserStartNodes`). Public signatures stay
binary compatible: new constructors with the old ones kept as `[Obsolete]` proxies, and new
result fields added as `init` properties rather than new positional parameters.

## Tasks

- [x] Children and tree path tools find drafts: `get_umbraco_content_children` and
      `get_content_tree_path` read from `IEntityService` / `IDocumentNavigationQueryService`,
      `ParentKey` optional (omitted = root), each item gets its published state and a URL only
      when published. Tests: a draft at the root and a draft child are both listed; a user with
      a start node sees nothing outside it.
- [x] `search_umbraco` finds drafts: search the `InternalIndex`, exclude trashed, resolve hits
      without the published cache, add published state, URL only when published, update the
      tool description. Tests: a draft at root and a draft child are found; a start-node user
      doesn't get pages outside it.
- [x] `semantic_search` description says it covers published pages only and to use
      `search_umbraco` to find drafts.

## Out of scope

- `get_content_by_route`: routes only exist for published pages.
- Media: media has no draft state.
- Indexing drafts into the semantic (vector) index: it only indexes published content today.
- `PublishUmbracoContentTool` and the content write path (other changes in flight).

## Decisions

Choices made during the build that this file left open. Dated, with who decided.

- 02-12-2026: Search queries the `InternalIndex` directly rather than through CMS
  `IIndexedEntitySearchService`. The service has no tag filter and drops relevance scores, and
  `search_umbraco` exposes both. Same index the backoffice reads; start nodes are still enforced
  per result by the read authorizer. Reversible before merge. (change-build, plan, agent)
- 02-12-2026: No draft fallback in `SemanticSearchTool`, against the approved note. The vector
  index only holds published pages, so the fallback could never fire; the tool description
  points to `search_umbraco` instead, and draft indexing is a follow-up. (change-build, plan, agent)

- 02-12-2026: Tree order from IDocumentNavigationQueryService, entities from IEntityService loaded in groups of 2000; a start-node user's root list is filtered by the read authorizer, as the backoffice tree does (change-build, task 1, agent)
- 02-12-2026: Search result names come from the entity (default-language name), not the published item in the ambient culture; media still resolves from the published cache (change-build, task 2, agent)

- 02-12-2026: `ParentKey` stays a required `Guid`; the empty GUID lists root pages. A
  `= default` made it optional but broke the tool schema live (every agent with tools failed);
  `Guid?` would change public types. A new test builds every core tool's schema. (change-build,
  smoke fix, agent)
- 02-12-2026: Names, published state and URL follow the requested culture, else the current one,
  falling back to the default name. Each tool gets an optional `Culture` init property (binary
  compatible). A page not published in that culture, or unroutable ("#"), has no URL. Replaces the
  earlier default-language-name choice, which undid part of #821. (maintainer, stop 2)

## Follow-ups

- Semantic search can't find draft pages: its index only holds published content. Drafted as an issue.
- Tool results show the default-language name on multilingual sites: folded in at stop 2.
- Children tool loads every child before paging; a very large folder costs several queries per call. Left as is (the old code also checked access per child).

## Log

PR: https://github.com/umbraco/Umbraco.AI/pull/833

Demo site: demos/v19/Umbraco.AI.DemoSite, started at the end for the smoke test (port via `git wdp-port`).

- Task 1: `6f4fd3d1d`. 2538 unit tests pass; draft at root and draft child listed, start-node user can't see outside; review PASS (round 2, chunked entity loads)
- Task 2: `bf8b9f879`. 2544 unit tests pass; draft at root and draft child found, trashed and outside-start-node hits dropped; fail-first on trash exclusion; review PASS
- Task 3: `09cc0d250`. Search unit tests 52 pass; description-only change, reviewed inline

## v19 port

- 02-12-2026: CMS 19 moved search into core, so v19's `search_umbraco` uses `ISearcherResolver`, not Examine. The port searches the `Umb_Content` draft index (`DraftContent`) in place of `Umb_PublishedContent`, and keeps the recycle bin out with a negated `Umb_PathIds` filter on the recycle bin key (content and media), as the CMS backoffice search does, in place of the `InternalIndex` and `__Path` query. Hits are keys, so content loads via `IEntityService.GetAll(Document, Guid[])`. The tree tools ported unchanged. (change-backport, agent)
