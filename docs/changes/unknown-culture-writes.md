# Refuse writes to a language a page doesn't have

Branch `v18/topic/unknown-culture-writes`, cut from `v18/dev`. Source: tracker issue #825.

> **Ported to v19.** This copy is on `v19/topic/unknown-culture-writes`, a port of PR #827 as
> of `49073de53`. The text below is the v18 plan; v19 differences are under Decisions and Log.

## Problem

On a page that exists only in Swedish, blocks the AI adds end up in a new, empty English version
of the page. The editor never asked for an English version. The AI is never told which languages
a page has, so it guesses, and nothing stops a wrong guess from creating a new language version.

## Repro

Demo site, English default language plus Swedish, English backoffice user. A culture-variant page
that has only an `sv-SE` version.

1. Agent tools: ask an agent to add a block to the page. When the model calls
   `add_umbraco_content_item` with `culture: "en-US"`, it returns Success and the page gains an
   `en-US` version. Expected: an error that lists `sv-SE` as the page's only language.
2. Copilot: with English picked above the content tree, open the page (the editor opens its
   empty `/en-US` version) and ask Copilot to add a block. The block is staged into `en-US`.
   Expected: Copilot refuses and says the page has no English version, only `sv-SE`.
3. Language access: a user whose group may edit only English asks an agent to change the
   Swedish text on a page. The tool returns Success, but the CMS drops the Swedish change.
   Expected: the tool refuses and says the user can't edit Swedish.

## Cause

- `ContentPropertyValueOperationHelper.TryResolveCulture`
  (`Umbraco.AI/src/Umbraco.AI.Core/Tools/Umbraco/ContentPropertyValueOperationHelper.cs:207`)
  returns early for any non-empty culture and never checks `content.AvailableCultures`.
  - Same cause, same fix: every caller. That is `ExecuteAsync` in the same helper (set, add,
    clear, remove and move through `set_umbraco_content_value`, `add_umbraco_content_item`,
    `clear_umbraco_content_value`, `remove_umbraco_content_item`, `move_umbraco_content_item`)
    and `UpdateUmbracoContentTool` (line 134).
- Most content write tools don't pass the culture they write to
  `IUmbracoWriteAuthorizer.AuthorizeContentAsync`, so the user's language access isn't checked
  up front (`ContentPropertyValueOperationHelper.cs:93`, `UpdateUmbracoContentTool.cs:122`,
  `CreateUmbracoContentTool.cs:84`). Only publish and unpublish pass it.
- Copilot's write tools stage into the editor's active variant
  (`#resolveActiveVariant`,
  `Umbraco.AI.Agent.Copilot/src/Umbraco.AI.Agent.Copilot/Client/src/copilot/tools/entity/internal/property-value-tool-base.ts:268`)
  without checking that the variant exists on the document.
- Why the model guesses English:
  - The Entity Context (`CmsEntityFormatHelper`) and `UmbracoContentItem` carry no cultures.
  - The Culture argument descriptions on every content tool use `'en-US'` as the example.
  - The user's backoffice language (`Language: en-US`) is in the prompt.

## Approach

Check the requested culture before every content write, the way the backoffice does, and tell
the model the page's cultures up front so it doesn't have to guess.

- **Language access on every content write.** Each content write tool passes the culture(s) it
  writes to `IUmbracoWriteAuthorizer.AuthorizeContentAsync`, which already checks the user's
  language access (`IsDeniedForCultures`). Today only publish and unpublish do. Covers set, add,
  clear, remove and move (through `ContentPropertyValueOperationHelper.ExecuteAsync`), update,
  create, publish and unpublish. Without it, the CMS quietly drops values for a language the user
  can't edit, so the tool says "Success" while nothing changed. Now the tool says why.
- **A culture the item doesn't have.** `TryResolveCulture` matches the culture case-insensitively
  against `AvailableCultures` and returns the item's own spelling. A write into a new culture is
  allowed only when all of these hold, which match the CMS's own rules:
  - the culture is a configured site language,
  - the content type varies by culture,
  - the user's groups allow that language,
  - the call is `update_umbraco_content` with both `Culture` and a `Name` for it.

  Anything else is refused with the item's cultures and the other cultures this user may add,
  and the hint to call `update_umbraco_content` with `Culture` and `Name`. A new version never
  borrows another culture's name (the `ContentToolHelpers.GetCurrentName` fallback). A culture
  passed for an invariant item is ignored (null), as the CMS expects.
- **Read side:** `UmbracoContentItem` gains an init-only `Cultures` list (culture, name,
  published, default). It's a non-positional property, so the record's constructor doesn't change
  and no `[Obsolete]` proxy is needed. `get_umbraco_content` and the write tools' results fill it.
- **Entity Context:** the document adapter adds the document's existing cultures and the one
  being edited to its serialized data. `CmsEntityFormatHelper` prints them as two lines
  (`Editing culture`, `Cultures on this item`). This only adds to the existing snapshot; the
  runtime context stays in the system prompt (#824 moves it).
- **Copilot:** before staging, the tool base checks the target variant exists on the document.
  If it doesn't, the tool refuses with `variant-not-created`, naming the cultures the page has and
  pointing to `update_umbraco_content` with `Culture` and `Name` to add a translation. This holds
  whether the variant came from the open editor or from an explicit `culture` argument.
- Culture argument descriptions drop the `'en-US'` example for neutral wording: "the item's
  culture code, as listed in its cultures".

Why not a new "create culture" flag on every tool: it adds an argument to ten tools for a rare
case. `update_umbraco_content` already sets a name, which a new version needs.

## Tasks

- [x] Language access on every content write: pass the written culture(s) to
      `AuthorizeContentAsync` from the property-value helper, update, create, publish and
      unpublish (for a culture-variant item with no culture given, the cultures it would touch).
      Unit tests with a user denied one language, for each write path.
- [x] Unknown-culture rule: `TryResolveCulture` validates against `AvailableCultures`
      (case-insensitive, invariant items ignore the culture); `update_umbraco_content` may add a
      culture only when it's a configured language, the type varies by culture, the user may edit
      it, and `Name` is set. No borrowed names. Errors list the item's cultures and the cultures
      the user may add. Neutral Culture descriptions on all content tools. Unit tests.
- [x] Expose cultures: init-only `Cultures` on `UmbracoContentItem` from `BuildContentItem` and
      `BuildEnrichedContentItem`; document adapter serializes existing + active cultures;
      `CmsEntityFormatHelper` prints them. Unit tests (C#) and Vitest.
- [x] Copilot refuses to stage into a variant the document doesn't have yet. Vitest for the tool
      base. Screen: Content > the Swedish-only page opened with English selected above the tree,
      Copilot panel.
- [x] Live smoke on the demo site with Anthropic: both repro paths refused, Swedish writes still
      work, `update_umbraco_content` with `Culture` + `Name` adds a translation, and a user whose
      group is denied one language gets a clear refusal for it.

## Out of scope

- Moving the runtime context (user language etc.) out of the system prompt (#824, PR #826).
- A separate `get_umbraco_content_cultures` tool.
- Media and member cultures.
- Porting to v17 and v19 (separate `change-backport` runs).

## Decisions

Choices made during the build that this file left open. Dated, with who decided.

- 01-12-2026: Publish with no culture on a culture-variant item is not expanded to all cultures; the CMS refuses that call itself. Unpublish with no culture checks all the item's cultures (change-build, task 1, agent)
- 01-12-2026: Cultures the user may add are found by asking the write authorizer once per configured language the item lacks, so the public IUmbracoWriteAuthorizer interface is unchanged (change-build, task 2, agent)
- 01-12-2026: An empty culture on a culture-variant item with one culture still uses that culture; invariant and segment-only items ignore any culture (change-build, task 2, agent)
- 01-12-2026: Content item Default flag is null when the caller doesn't know the default language (published-content paths); Get, Create and Update tools fill it from ILanguageService (change-build, task 3, agent)
- 01-12-2026: Adapter lists only saved variants: in-memory variants with no state are left out so an unsaved language isn't reported as existing (change-build, task 3, agent)
- 01-12-2026: Copilot refuses a culture the document has no saved version in even for an invariant property, since staging targets the document variant; new documents and unknown state fail open (change-build, task 4, agent)
- 01-12-2026: Copilot keeps its own copy of the "which cultures does this page have" read instead of a new public Core export, so Copilot needs no newer Core (change-build, whole-change review, agent). Replaced 02-12-2026, see below.
- 02-12-2026: Share the read from Core instead: `readDocumentCultures` and its types are public Core exports, Copilot imports them, and Copilot's floor goes to Core 18.8.3 (npm peer `^18.8.3`, Agent.UI `[18.4.1, …)` override in Copilot) (PR #827 review, user)
- 01-12-2026: The language access check for the resolved culture lives in one place, `ContentCultureResolver`, which every content write calls (change-build, whole-change review, agent)
- 02-12-2026: v19 port: floors stay at 19.0.0-rc.1 (npm peer `^19.0.0-rc.1`, no Copilot Agent.UI override). Every v19 product is 19.0.0-rc.1 in lockstep and the next v19 version isn't set yet; the floors are raised at the next v19 release, as for granular permissions (#805) (change-backport, agent)

## Follow-ups

- A shared (non-language) property on a multi-language item is still dropped silently when the user can't edit the default language and `AllowEditInvariantFromNonDefault` is off; the tool still says Success.
- Copilot's editor tools still stage values into a language the user can't edit; the backoffice drops them on save, but the tool says it worked.
- `search_umbraco` doesn't find unpublished root pages, so the agent needed the page key during the live check.

## Log

### v18 (source, PR #827)

The screenshots named below stay on PR #827; they weren't ported.

Demo site: https://127.0.0.1:44306 (admin@example.com / password1234). Start: `cd demos/v18/Umbraco.AI.DemoSite && dotnet run --launch-profile DemoSite`. Log: `.umbraco-devkit/demo.log`. Anthropic connection `anthropic-demo`.

- Task 1: `26d60dc5c`. Build 0 errors; 2512 unit tests pass (new denied-language tests for helper, update, create, publish, unpublish); format clean on changed src files; reviewer PASS. Live smoke deferred to the final task.
- Task 2: `be829a3f8`. Build 0 errors; 2520 unit + 42 integration tests pass (new unknown-culture tests for update and helper); format clean on changed files; checks clean; reviewer PASS round 1. Live smoke deferred to the final task (needs a backoffice user context).
- Task 3: `7f5cbac93`. Build 0 errors; 2525 unit + 324 vitest pass (new cultures tests for get tool, formatter, document adapter); prettier and dotnet format clean on changed files; checks clean; reviewer FAIL round 1 (unsaved culture counted as existing, Default false when unknown), both fixed with tests, fixes not re-reviewed. Live smoke deferred to the final task.
- Task 4: `941f654fc`. Build 0 errors (core, copilot); 53 copilot + 331 core vitest pass (new tool-base and existing-cultures tests); prettier clean on changed files; reviewer FAIL round 1 (new documents refused, vitest alias, public helper, message wording), fixed with tests, round 2 PASS on code (only the Decisions line placement open, moved by hand). Live smoke deferred to the final task.
- Review fixes: `48790a3f3`. Whole-change review FAIL (Copilot imported a new Core export; access check in two places), fixed, re-review PASS.
- Task 5: live smoke on the demo site, UI only. Copilot on the Swedish-only page with English open: the model read the cultures and wrote to sv-SE; told to use en-US, `add_item` returned `variant-not-created` naming sv-SE (s1b). Entity Context answered "sv-SE only" (s2). `update_umbraco_content` en-US without Name refused with the cultures (s3); with Culture + Name created en-US "Swedish page B", sv-SE name kept (s4). English-only user: sv-SE update refused "You do not have access to edit the language(s): sv-SE.", en-US update saved (s6). Copilot runs used the site's default chat profile (OpenAI); Workspace runs used Anthropic.
- Shared helper: Copilot's copy removed; `readDocumentCultures` exported from Core; Copilot floor raised to Core 18.8.3. `npm run test:core` 331, `npm run test:copilot` 53 pass; review PASS.

### v19 port

- Port of #827 at `49073de53` to `v19/dev`: the six code commits cherry-picked with `-x`. Task 1 conflicted only in tests next to v19's invariant-for-variant tests; kept both. The v19-only invariant-for-variant tests now give their mock page an en-US version and allow that language (extra `test(core)` commit). Floors unchanged (see Decisions).
- Build 0 errors (Umbraco.AI, Copilot); 2616 unit + 34 integration tests pass; vitest core 298, copilot 53 pass; npm build core/agent/agent-ui/copilot OK; dotnet format and prettier clean on changed files. Reviewer PASS round 1.
- Live smoke on the v19 demo site (UI only, Copilot sidebar): `set_value` en-US on a Swedish-only page refused with `variant-not-created`, listing sv-SE and the `update_umbraco_content` hint; no en-US version created, sv-SE unchanged. Copilot reported sv-SE only when asked. Adding a translation with `update_umbraco_content` was not run live: the site has no chat that offers that tool. Unit tests cover it.
