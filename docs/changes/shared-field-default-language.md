# Refuse AI writes to shared fields a user can't edit

Branch `v18/topic/shared-field-default-language`, cut from `v18/dev`. Source: tracker issue #831.

## Problem

On a page with several languages, a user who can only edit a non-default language asks the AI
to change a shared field (a property that doesn't vary by culture). The tool says it worked, but
Umbraco keeps the old value. The backoffice shows that field as read-only for this user. This
only happens when `Umbraco:CMS:Content:AllowEditInvariantFromNonDefault` is `false`.

## Repro

Demo site with English (default) and a second language, `AllowEditInvariantFromNonDefault`
turned off with the environment variable
`Umbraco__CMS__Content__AllowEditInvariantFromNonDefault=false` (the demo template turns it on).
A culture-variant page with a shared text property. A backoffice user whose group may edit only
the second language.

1. Agent tools: ask an agent to change the shared property on that page in the second
   language. `set_umbraco_content_value` (or `update_umbraco_content`) returns Success, but the
   saved value is unchanged. Expected: the tool refuses with "Shared properties can only be
   edited in the default language".
2. Copilot: open the page in the second language and ask Copilot to change the shared property.
   The backoffice shows the field as read-only, but Copilot stages a value into it. Expected:
   Copilot refuses with the same message.

## Cause

- The CMS drops the write on purpose. `ContentEditingServiceBase.EnsureOnlyAllowedFieldsAreUpdated`
  (Umbraco CMS `src/Umbraco.Core/Services/ContentEditingServiceBase.cs:902-929`,
  `release-18.3.2`) restores every invariant property's old value when the setting is off and
  the user can't edit the default language. Invariant properties whose editor can merge
  (Block List, Block Grid, rich text) are merged instead, which keeps the shared parts as they
  were. The save still reports success.
- Our write tools never check this rule before saving, so they report Success.
  - `ContentPropertyValueOperationHelper.ExecuteAsync`
    (`Umbraco.AI/src/Umbraco.AI.Core/Tools/Umbraco/ContentPropertyValueOperationHelper.cs`):
    `set_umbraco_content_value`, `clear_umbraco_content_value`, `add_umbraco_content_item`,
    `remove_umbraco_content_item`, `move_umbraco_content_item` (the block-editor writes). Fixed here.
  - `UpdateUmbracoContentTool.ExecuteAsync`
    (`Umbraco.AI/src/Umbraco.AI.Core/Tools/Umbraco/UpdateUmbracoContentTool.cs`). Fixed here.
  - Copilot's frontend adapters stage straight into the workspace with `setPropertyValue`, never
    asking the workspace's `propertyWriteGuard`, which is what makes the field read-only in the
    backoffice (`UmbDocumentAllowEditInvariantFromNonDefaultControllerBase`, rule message
    "Shared properties can only be edited in the default language"):
    `document.adapter.ts` `applyValueChange` and `block.adapter.ts` `applyValueChange`
    (`Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/entity-adapter/adapters/`).
    Copilot's property tools all go through these. Fixed here.
- Same path, folded in:
  - `update_umbraco_content` tags every value it sends with the page's culture, shared
    properties included (`UpdateUmbracoContentTool.cs`, the `PropertyValueModel` built from
    `args.PropertyValues`). Shared properties must be sent with no culture.
  - The empty-value check after a set in `ContentPropertyValueOperationHelper` blames the
    property editor ("could not read it") whenever the saved value is empty. For a shared field
    that was already empty and that the CMS kept unchanged, that's wrong: the editor read it
    fine, Umbraco just kept the old value.
- Not the same cause: `CreateUmbracoContentTool` (a new page has no existing values to restore)
  and media tools (media has no language access). `PublishUmbracoContentTool` is being changed
  on another branch and isn't touched here.

## Approach

Add one internal check, `SharedPropertyEditGuard`, that matches the CMS rule: the content type
varies by culture, the target root property doesn't vary by culture,
`ContentSettings.AllowEditInvariantFromNonDefault` is `false`, and the user can't edit the
default language (checked with `IUmbracoWriteAuthorizer.AuthorizeContentAsync` and the default
language's ISO code). When all hold, the write is refused with "Shared properties can only be
edited in the default language" plus one line of what to do next. It refuses every write to a
shared root property, block editors included, because the backoffice makes the whole property
read-only in that case too. `ContentPropertyValueOperationHelper.ExecuteAsync` checks the path's
root property; `UpdateUmbracoContentTool` checks each alias in `PropertyValues`. The settings come
from `IOptionsMonitor<ContentSettings>`. The tools' newest constructors (added after 18.8.2, so
unreleased) take the extra dependency; released constructors stay as `[Obsolete]` proxies. On the
frontend, both adapters ask the workspace's `propertyWriteGuard`
(`getIsPermittedForVariantAndProperty`) before `setPropertyValue` and refuse with the rule's
message, so Copilot follows exactly what the editor shows. Checking up front, not after the save,
gives the model a clear reason instead of a quiet no-op.

## Tasks

- [x] Backend guard: add `SharedPropertyEditGuard`, use it in `ContentPropertyValueOperationHelper.ExecuteAsync` (all five tools) and `UpdateUmbracoContentTool`; send shared properties from `update_umbraco_content` with no culture. Unit tests with the setting on and off, user with and without default-language access, shared and culture-variant properties, invariant page.
- [x] Empty-value check: when the saved value is the same as before the save, don't blame the property editor; say Umbraco kept the previous value. Keep the "could not read it" message when the value changed to empty. Unit tests for both.
- [x] Copilot adapters: `document.adapter.ts` and `block.adapter.ts` check the workspace's `propertyWriteGuard` before `setPropertyValue` and refuse with "Shared properties can only be edited in the default language". Vitest tests for permitted and refused. Screen: Content > a culture-variant page opened in a non-default language > Copilot.

## Out of scope

- `PublishUmbracoContentTool` (another branch, `v18/topic/publish-language-access`).
- Variant values inside an invariant block property (the CMS merge would keep them). The
  backoffice makes the whole property read-only here, so the tools refuse it too.
- `CreateUmbracoContentTool` and media tools (not the same cause).
- Telling the model up front which properties are shared (Entity Context changes).

## Decisions

Choices made during the build that this file left open. Dated, with who decided.

- 02-12-2026: Refuse every write to a shared root property under the rule, block editors included, matching the backoffice's read-only field rather than the CMS's narrower merge (issue-resolve, plan, agent)
- 02-12-2026: Default-language access checked through `IUmbracoWriteAuthorizer.AuthorizeContentAsync` with the default ISO code, reusing the CMS's own culture check (issue-resolve, plan, agent)
- 02-12-2026: Change the unreleased newest constructors in place rather than adding another obsolete proxy layer (issue-resolve, plan, agent)
- 02-12-2026: Guard returns no refusal when the default language ISO code is empty (change-build, task 1, agent)
- 02-12-2026: A property alias not found on the content is treated as not shared; the CMS reports it as before (change-build, task 1, agent)
- 02-12-2026: In update_umbraco_content an unknown alias keeps the page culture (change-build, task 1, agent)
- 02-12-2026: Unchanged-value branch returns Fail without a restore call; DeepEquals null/null counts as unchanged (change-build, task 2, agent)
- 02-12-2026: Refusal message is the denying guard rule's own message (via getRules), with a generic read-only fallback; any guard denial is refused, not only the shared-field rule (change-build, task 3, agent)
- 02-12-2026: Dataset variant: document uses the active split-view variant, block uses content.getVariantId(), both fall back to the change's culture/segment (change-build, task 3, agent)
- 02-12-2026: Whole-change review folded in: the write guard is asked about the write target's variant (change.culture/segment) with the active view as dataset, and the adapters also honor the workspace's readOnlyGuard (dataset or target variant read-only refuses), same cause as #831 (change-build, finish, agent)
- 02-12-2026: Copilot follows the editor's rule (shared fields read-only in any non-default language when the setting is off), while backend tools follow the server rule (only users without default-language access); each matches its own surface (change-build, finish, agent)

## Follow-ups

- None outside this cause. Non-blocking review suggestion: use `UmbVariantId.compare` for the rule-message lookup in `property-write-guard.ts`.

## Log

PR: https://github.com/umbraco/Umbraco.AI/pull/834
Demo site: https://localhost:$(git wdp-port) (port from `git wdp-port` in this worktree), started with `cd demos/v18/Umbraco.AI.DemoSite && Umbraco__CMS__Content__AllowEditInvariantFromNonDefault=false dotnet run --launch-profile DemoSite`, log /private/tmp/claude-501/-Users-matt-Documents-Work-Umbraco-Umbraco-AI/7a39bc3c-ee90-4df8-b13f-e9a3b4062eb3/scratchpad/demo-831.log. Restart with the same env var after server changes.

- Task 1: `0eda4f4d1`. Full dotnet build clean; dotnet test Umbraco.AI.slnx: 2535 unit + 42 integration pass; new tests fail without the guard/null-culture change; dotnet format clean on changed files; pre-review checks clean; review round 1 FAIL (format only), round 2 fixes verified by format check + tests; demo site restarted with AllowEditInvariantFromNonDefault=false and answers 200 (no live refusal call made)
- Task 2: `7f1a62437`. dotnet build Umbraco.AI.slnx clean; dotnet test: 2536 unit + 42 integration pass; new test fails without the change; dotnet format clean on changed files; review PASS; demo site restarted with AllowEditInvariantFromNonDefault=false and answers 200 (no live call of the new message, caller does full live check)
- Task 3: `f3e2d85d2`. npm run test:core 340 pass; npm run build:core clean; prettier clean; review round 1 FAIL (block dataset variant read from missing workspace method), fixed to content.getVariantId + test, fix verified by tests; live smoke on demo site (AllowEditInvariantFromNonDefault=false, da-DK): document adapter refused shared field with the rule message and staged in en-US; block adapter and Copilot chat not live-checked
- Finish: whole-change review FAIL (format in 5 test files) + suggestions folded in; re-review PASS. dotnet test 2536 unit pass, npm run test:core 346 pass. Live repro PASS on demo site (setting off, user limited to da-DK): set_umbraco_content_value and update_umbraco_content via the AG-UI stream endpoint both refused with "Shared properties can only be edited in the default language", stored value unchanged; control with all languages succeeded. Ran on the OpenAI-backed content-assistant agent (no Anthropic agent configured on that site).
