# Build log

## 02-12-2026: Built in a cloud session (T1–T14, T16)

| Task | State | Notes |
|---|---|---|
| T1 Core resolver | Done | Override key replaces the assigned list; unknown ids skipped |
| T2 `AITestRunOverrides` | Done | Old overloads obsolete ("Will be removed in v21."); see DECISION-LOG for the `AITestFeatureBase` change |
| T3 Picker | Done | `uai-knowledge-set-picker`; missing ids stay listed |
| T4/T7 Prompt | Done | Column + migrations `UmbracoAIPrompt_AddKnowledgeSetIds` |
| T5/T6 Agent | Done | Config is JSON; no migration |
| T8/T9 Tests feature | Done | Columns + migrations `UmbracoAI_AddTestKnowledgeSetIds`; versioning matches contexts (not snapshotted) |
| T10 Management API | Done, clients hand-edited | `generate-client` needs the demo site; see DECISION-LOG |
| T11 Deploy | Done | No dependencies for knowledge sets |
| T12/T13 Editors | Done | "Knowledge" after "Contexts" |
| T14 Seed | Done | Migration records a cutoff; startup handler seeds (see DECISION-LOG) |
| T15 Manual check | **Not done** | Needs the v19 demo site (Node 24, which couldn't be installed here) and a model key |
| T16 Wrap-up | Done | Results below |

### Results

- `dotnet test`: Umbraco.AI (2,781 unit + 42 integration), Agent (526 + 87), Prompt (217 + 45),
  Agent.Deploy (30), Prompt.Deploy (19): all pass, except
  `UrlValidatorTests.ValidateAsync_WithPublicAddress_IsValid` (IPv6 literal), which fails the same way
  on the base commit in this sandbox.
- `dotnet build`: Automate and Copilot.Workspace (dependents) build.
- `npm run build:core|agent|prompt` and `npm test`: pass.
- Format: `dotnet format` / `prettier` report nothing new on changed lines (the files have older issues
  at their top, left alone).

### Still to do before merge

1. T15 by hand on the v19 demo site (Anthropic): assigned vs unassigned agent, prompt, a test
   variation with a knowledge set override, and the upgrade seed against a copy of a pre-change
   database (check Deploy artifacts are rewritten if Deploy is installed).
2. `npm run generate-client` against the running demo site; commit any difference.
