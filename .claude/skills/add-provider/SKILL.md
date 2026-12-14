---
name: add-provider
description: Scaffolds a new AI provider package (Umbraco.AI.X) following the established provider plugin pattern. Use when adding support for a new AI vendor (e.g., Cohere, Groq, xAI, DeepSeek). Covers code, config, marketplace metadata, install scripts, and CI registration.
argument-hint: [vendor name, e.g. "Cohere"]
---

# Add AI Provider

Scaffold a new Umbraco.AI provider package for a given AI vendor, matching the conventions of the 6 existing providers (OpenAI, Anthropic, Google, Amazon, MicrosoftFoundry, Mistral).

## When to use

User asks to "add a provider for X", "wire up Y to Umbraco.AI", or similar.

**Anthropic and Mistral are the simplest references to copy from** — single-project structure, chat-only (Anthropic) or chat + embedding (Mistral). Read those before writing new code.

## Current environment

- Working directory: !`pwd`
- Git branch: !`git branch --show-current 2>/dev/null || echo "not in git repo"`

## Workflow

1. Research the vendor's .NET SDK
2. Decide capabilities and scope
3. Set up an isolated worktree on the target version line
4. Scaffold the provider
5. Register across the monorepo
6. Build + smoke-test in the demo site
7. Commit + push + PR
8. Consider backporting to other active version lines

---

## 1. Research phase

Before writing any code, answer these questions. Web searches + `WebFetch` on the SDK repo are usually enough.

| Question | Why it matters |
|---|---|
| Is there a Microsoft.Extensions.AI-compatible .NET SDK? | If yes, wiring is trivial. If no, consider wrapping an OpenAI-compatible endpoint or writing a thin HTTP client. |
| What's the NuGet package name + latest stable version? | Goes into `Directory.Packages.props`. |
| License? | MIT/Apache preferred. Flag restrictive licenses to user. |
| How do you get `IChatClient` from the SDK's client? | Determines the `CreateClient` body. Common patterns: `.AsIChatClient(modelId)`, `.SomeProperty` (already IChatClient), or wrap via `ChatClientBuilder`. |
| How do you get `IEmbeddingGenerator<string, Embedding<float>>`? | Same question for embeddings. |
| How do you list models? | Usually `client.Models.GetAsync()` or similar — returns a list with `.Id` per model. |
| What's the default endpoint? Can it be overridden? | Determines whether `Settings` has an `Endpoint` field. |
| Model naming conventions? | Drives the regex include/exclude patterns in capabilities. List a few examples. |

If the SDK doesn't expose a `models` endpoint, the capability can return a hard-coded list from a static array.

## 2. Decide scope

Match the user's intent. By default, if unsure:

| Capability | Include |
|---|---|
| Chat | Yes if SDK supports text generation (nearly always) |
| Embedding | Yes if the vendor offers embedding models |
| Speech-to-text | Only if explicitly asked — rare |

Skip unusual capabilities (moderation, OCR, image gen) unless Umbraco.AI.Core has a capability base class for them. Check `Umbraco.AI/src/Umbraco.AI.Core/Providers/` for `AI*CapabilityBase` classes before promising support.

## 3. Set up an isolated worktree

Branches are version-prefixed (`vN/dev`, `vN/main`, `vN/topic/<name>`, …) — see the root `CLAUDE.md` Branch Model. A new provider targets a single version line's `vN/topic/<name>` branch, normally cut from the latest active line's `vN/dev` (currently `v18/dev`) unless the user asks to start from an older supported line instead.

**Already in a worktree made for this work?** If the session started inside a linked worktree (`git rev-parse --git-dir` differs from `git rev-parse --git-common-dir`) whose branch is named for this provider (`vN/topic/<name>` where `<name>` contains the provider id, e.g. `add-<provider-id>-provider`), use it as it is and skip to step 4. Check its `vN/` prefix is the intended version line first; if not, ask. A linked worktree on a branch for other work: stop and ask. Don't add the provider there, and don't create a worktree from inside it without asking.

Otherwise, make a worktree the way the root `CLAUDE.md`'s "Worktrees" section says, rather than a bare `git checkout -b`:

1. Name it for the provider and the version line, e.g. `v18/add-<provider-id>-provider`. That gives the branch `v18/topic/add-<provider-id>-provider`, based on `origin/v18/dev`, and switches the session into it.
2. Check the branch and base are the intended line (`git branch --show-current`, `git log --oneline -1`). If not, remove it the way that section says and make it again with the right `vN/` in the name.
3. Keep a tracking task open (`Worktree: <name>` — path + branch) per `CLAUDE.local.md` so the location survives context compression.

## 4. Scaffold the provider

**`<ProviderName>` is the vendor/company name, never the model name.** E.g. `Umbraco.AI.ZAI` and `Umbraco.AI.Alibaba` (Qwen), not `Umbraco.AI.GLM` or `Umbraco.AI.Qwen` — a vendor may ship several model families under one provider package, so naming it after whichever model shipped first is wrong even if that's the only model supported today.

Directory layout (use Anthropic as the template):

```
Umbraco.AI.<ProviderName>/
├── src/Umbraco.AI.<ProviderName>/
│   ├── <ProviderName>Provider.cs
│   ├── <ProviderName>ProviderSettings.cs
│   ├── <ProviderName>ChatCapability.cs
│   ├── <ProviderName>EmbeddingCapability.cs        # if applicable
│   ├── <ProviderName>ModelUtilities.cs
│   ├── Umbraco.AI.<ProviderName>.csproj
│   ├── .gitignore                                   # contains: !wwwroot/
│   └── wwwroot/
│       ├── umbraco-package.json
│       └── lang/en.js
├── Umbraco.AI.<ProviderName>.slnx
├── Directory.Build.props
├── version.json                                     # start at "N.0.0", N = the target branch's CMS major (NOT "1.0.0")
├── changelog.config.json                            # { "scopes": ["<provider-id>"] }
├── CHANGELOG.md                                      # must include an actual initial entry, not just the header
├── README.md
├── CLAUDE.md
├── umbraco-marketplace.json
└── umbraco-marketplace-readme.md
```

### Key code patterns to copy

**Provider class** — `[AIProvider("<id>", "<Display Name>")]`, inherit `AIProviderBase<TSettings>`, take `IAIProviderInfrastructure` + `IMemoryCache` in ctor, call `WithCapability<...>()` for each capability, expose a `static CreateXClient(settings)` factory and an `internal async Task<IReadOnlyList<string>> GetAvailableModelIdsAsync(settings, ct)` with 1-hour caching keyed off the API key hash.

**Settings class**:

```csharp
public class <ProviderName>ProviderSettings
{
    [AIField(IsSensitive = true)]
    [Required]
    public string? ApiKey { get; set; }

    // Optional — omit if vendor doesn't support custom endpoints
    [AIField]
    public string? Endpoint { get; set; } = "https://api.vendor.com";
}
```

**Capability class** — primary constructor taking provider, inherit `AIChatCapabilityBase<TSettings>`, define `DefaultXModel` const and override `DefaultModelId => DefaultXModel` (Core uses it to drop settings the default model rejects when a caller names no model; without it they are sent anyway), include/exclude regex arrays, override `GetModelsAsync` (filter cached model list + map through `<ProviderName>ModelUtilities.FormatDisplayName`), override `CreateClient` (or `CreateClientAsync` if model resolution needs the API).

**Creating the `IChatClient`** — depends on the SDK:

```csharp
// Pattern A: SDK has .AsIChatClient(modelId) that bakes modelId in
return <Provider>Provider.Create<Provider>Client(settings).AsIChatClient(modelId ?? DefaultChatModel);

// Pattern B: SDK exposes an IChatClient but doesn't take modelId
var client = <Provider>Provider.Create<Provider>Client(settings).Completions; // or similar
return new ChatClientBuilder(client)
    .ConfigureOptions(options => options.ModelId ??= modelId ?? DefaultChatModel)
    .Build();
```

Same decision applies to `IEmbeddingGenerator` — use `EmbeddingGeneratorBuilder<string, Embedding<float>>` for Pattern B.

**ModelUtilities** — lives in `namespace Umbraco.AI.Extensions` (NOT the provider's namespace), `internal static class`, exposes `FormatDisplayName(string modelId)`. Format rules vary per vendor. Look at `AnthropicModelUtilities` (handles date suffixes, compound version numbers) for a non-trivial example and `MistralModelUtilities` for a simple one.

### csproj

Copy Anthropic's csproj verbatim, change:
- `<Title>`, `<Description>`, `<PackageTags>` — vendor-specific
- `<StaticWebAssetBasePath>App_Plugins/UmbracoAI<ProviderName></StaticWebAssetBasePath>` — must match `wwwroot/umbraco-package.json` path references
- `<PackageReference Include="<VendorSdkPackage>" />` — the SDK
- `InternalsVisibleTo` target — `Umbraco.AI.<ProviderName>.Tests.Unit` (even though no tests exist)

### wwwroot/umbraco-package.json

```json
{
  "name": "Umbraco AI <ProviderName> Provider",
  "$schema": "../umbraco-package-schema.json",
  "extensions": [
    {
      "type": "localization",
      "alias": "Uai.<ProviderName>.Localization.En",
      "weight": -100,
      "name": "English",
      "meta": { "culture": "en" },
      "js": "/App_Plugins/UmbracoAI<ProviderName>/lang/en.js"
    }
  ],
  "version": "1.0.0"
}
```

### wwwroot/lang/en.js

```javascript
export default {
    uaiFields: {
        <providerId>ApiKeyLabel: "<ProviderName> API Key",
        <providerId>ApiKeyDescription: "Enter your <ProviderName> API key to enable AI features.",
        // Add entries for any extra Settings fields (endpoint, orgId, etc.)
    },
};
```

The `uaiFields.<providerId><PropertyName>Label` / `Description` convention is what binds the UI strings to the `[AIField]` properties via the provider's `id`.

### Other top-level files

Copy Anthropic's versions and adjust:
- **`Directory.Build.props`** — change `<Product>` and `<PackageProjectUrl>`. Shared logo reference (`../assets/logo-128.png`) and LICENSE stay as-is. The `..` path resolves only because every provider sits one level under the repo root — keep the provider folder at the top level, don't nest it.
- **`Umbraco.AI.<ProviderName>.slnx`** — single project reference
- **`version.json`** — start at `"N.0.0"` where N is the target branch's CMS major (e.g. `18.0.0` on `v18/dev`, `17.0.0` on `v17/dev`) — **not** `"1.0.0"`. Package major versions track the CMS major version (see root `CLAUDE.md` "Major version alignment"); every other file/field that mentions a version floor (README/marketplace-readme "Umbraco.AI X.0.0+", CHANGELOG.md's version heading) must use the same N, not `1.0.0`.
- **`changelog.config.json`** — `{ "scopes": ["<provider-id>"] }` — this is what makes the scope valid for commitlint
- **`CHANGELOG.md`** — must have a real initial entry, not just the boilerplate header: `## [N.0.0](https://github.com/umbraco/Umbraco.AI/releases/tag/Umbraco.AI.<ProviderName>@N.0.0) (unreleased)` followed by `### feat` / `* **<provider-id>:** Add <ProviderName> AI provider`. After scaffolding, diff it against a reference provider's CHANGELOG.md to confirm the entry is actually there — it's easy to copy the header and forget the entry.
- **`README.md`** — describe features, models, requirements
- **`CLAUDE.md`** — per-package dev guide. Note: the Anthropic/OpenAI CLAUDE.mds have slightly stale examples — always read actual source for current conventions.
- **`umbraco-marketplace.json`** — `Category: "Artificial Intelligence"`, list provider-appropriate tags. Update `DocumentationUrl` to `https://github.com/umbraco/Umbraco.AI/tree/main/Umbraco.AI.<ProviderName>` and `RelatedPackages` to point to two or three other providers.
- **`umbraco-marketplace-readme.md`** — short marketplace description

## 5. Register across the monorepo

These edits are mandatory. Missing any one means CI or the demo site won't pick up your provider.

| File | Change |
|---|---|
| `Directory.Packages.props` (root) | **Only when introducing a new SDK package** not already in central package management. Add `<PackageVersion Include="<VendorSdkPackage>" Version="x.y.z" />` under the "Provider packages" group. Skip this if you're reusing an existing package (e.g., `Microsoft.Extensions.AI.OpenAI` for OpenAI-compatible vendors). |
| `Umbraco.AI.slnx` (root) | Add `<Folder Name="/Providers/<ProviderName>/">` with the csproj — keep alphabetical order |
| `scripts/install-demo-site.sh` | Two places: `add_product_projects "Umbraco.AI.<ProviderName>" "<ProviderName>"` and `dotnet add "$DEMO_PROJECT" reference …` |
| `scripts/install-demo-site.ps1` | Same, PS1 syntax |
| `scripts/install-package-test-site.sh` | `dotnet add package Umbraco.AI.<ProviderName> $PRERELEASE_FLAG` in the provider section |
| `scripts/install-package-test-site.ps1` | `Install-Package "Umbraco.AI.<ProviderName>"` in the provider section |
| `azure-pipelines.yml` | Add entry to `level1Products` matrix with `name`, `changeVar`, `hasNpm: false`. The `changeVar` convention is **first letter capitalized, rest lowercase, then `Changed`** — multi-word names get squashed (no internal capitals). Examples: `MicrosoftFoundry → MicrosoftfoundryChanged`, `HuggingFace → HuggingfaceChanged`, `OpenAI → OpenaiChanged`, `Anthropic → AnthropicChanged`. |

### Do NOT touch these (I've verified — adding your provider here would be inconsistent with the established pattern)

- `.github/ISSUE_TEMPLATE/01_bug_report.yml` / `.github/DISCUSSION_TEMPLATE/ideas.yml` — list only Core + OpenAI + Anthropic + a few add-ons. Google/Amazon/MicrosoftFoundry/Mistral aren't there either. Needs a separate coordinated cleanup.
- `.github/workflows/auto-labeler.yml` — same rationale.
- `.github/actions/pack-product/action.yml` and the shared pack stage in umbraco/Umbraco.Build — parametric, no hard-coded provider list.
- `release-manifest.json` — only required on `release/*` branches; the release skill picks up new products automatically.

## 6. Build + test

```bash
dotnet build Umbraco.AI.<ProviderName>/Umbraco.AI.<ProviderName>.slnx
```

First build generates `packages.lock.json` — commit it.

Then start the demo site:

```
/demo-site-management start
```

If demo not yet installed:

```
/repo-setup   # pick "Demo site only" to skip the heavier stuff, or "Full setup" first time
```

Log in (admin@example.com / password1234) → AI section → Connections → New connection. Your provider should appear in the dropdown. Plug in a real API key, create a profile, try the provider from any AI feature.

**A provider can have a unit test project, and should when it hand-writes its wire mapping.** SDK-backed providers usually rely on the demo-site smoke test below. A provider that builds its own HTTP/JSON (like `Umbraco.AI.TypeSafe`) should add `tests/Umbraco.AI.<ProviderName>.Tests.Unit`, modeled on the TypeSafe or OpenAI test csproj, faking only the `HttpMessageHandler`. Add it to both the product `.slnx` and the **root `Umbraco.AI.slnx`**, since CI only runs test projects listed there.

Either way, smoke test via the demo site. If the provider doesn't show up in the dropdown, check that:
- `[AIProvider]` attribute is present and the class is public
- `packages.lock.json` was regenerated (delete + rebuild if in doubt)
- The demo site's csproj (gitignored, created per-dev by the installer) includes a ProjectReference to your provider — if you ran the install-demo-site script, this should happen automatically

## 7. Commit + push + PR

A two-commit layout is suggested but not required — a single squash-style commit is also fine. Pick whichever reads cleaner for the change:

```bash
# Commit 1 — core provider package
git add Directory.Packages.props Umbraco.AI.slnx Umbraco.AI.<ProviderName>/
git commit -m "feat(<provider-id>): Add <ProviderName> AI provider"

# Commit 2 — registration elsewhere
git add azure-pipelines.yml scripts/install-demo-site.{sh,ps1} scripts/install-package-test-site.{sh,ps1}
git commit -m "chore(<provider-id>,ci): Register <ProviderName> in install scripts and CI pipeline"

git push -u origin vN/topic/add-<provider-id>-provider
```

Commitlint enforces: sentence-case subject, scope declared in a `changelog.config.json`, valid types. Your new `<provider-id>` scope is picked up automatically from the `changelog.config.json` you added.

Open the PR against `vN/dev` (the same line the branch was cut from) via the URL GitHub prints, or `gh pr create --base vN/dev`.

## 8. Consider backporting

Per the root `CLAUDE.md` "Keep Active Versions in Sync" policy: before treating the new provider as done, ask the user whether it should also ship on the other active version line(s) (e.g. a provider added on `v18/dev` may also be wanted on `v17/dev`). If so, follow the repo's Backport Workflow — branch a fresh `vN/feature/<name>` off the older line's `vN/dev` (not a forward-merge) and repeat steps 3-7 there. Respect each line's support phase (security phase → skip; EOL → skip unless explicitly requested).

## Gotchas (learned from adding Mistral)

- **`demos/v{major}/Umbraco.AI.DemoSite/*.csproj` is gitignored** — the installer generates it per-developer. Adding a ProjectReference to your local copy isn't enough; you MUST update the install scripts, or other developers won't have your provider registered.
- **`wwwroot/` at the repo root is gitignored** — opt back in per-provider with a local `.gitignore` containing `!wwwroot/` inside the provider's source directory.
- **Test projects are optional** — every provider's csproj declares `InternalsVisibleTo "Umbraco.AI.<ProviderName>.Tests.Unit"`. Add the test project when the provider has logic of its own worth testing (see step 6), and register it in the root `Umbraco.AI.slnx`.
- **CLAUDE.md in existing providers is slightly stale** — Anthropic's shows `[AIField("api-key", "API Key", AIFieldType.Password)]` but the actual source uses `[AIField(IsSensitive = true)]`. Always read the actual `.cs` file when matching conventions, not the docs.
- **Modeld filtering relies on conventions** — if the vendor adds a new model family next year, your regex won't cover it. Prefer broader patterns (e.g., `^mistral-` catches all current and future `mistral-*` families) over hard-coded model lists.
- **Vendor SDK may not bake modelId into its IChatClient** — use the `ChatClientBuilder.ConfigureOptions(o => o.ModelId ??= …)` pattern in that case. Same for embeddings with `EmbeddingGeneratorBuilder`.
- **`npm install` sometimes times out** on first run — `npm install --fetch-timeout=600000` is the workaround.
- **Learned from a sweep of Alibaba/Moonshot/OpenRouter/ZAI:** two of those four providers shipped with `version.json` left at `"1.0.0"` (this doc used to say to start there) instead of the CMS-major-aligned version, and two others were scaffolded with an empty `CHANGELOG.md` (header only, no initial entry). Both are now fixed on `v17/dev`/`v18/dev`, and this doc's instructions above are corrected — but if you're eyeballing an existing provider as a reference, verify it actually matches convention before copying from it; don't assume every already-merged provider is a clean example.

## Reference providers (by complexity)

| Provider | Good example of |
|---|---|
| Umbraco.AI.Anthropic | Simplest single-capability provider; `.AsIChatClient(modelId)` pattern |
| Umbraco.AI.Mistral | Chat + embedding; `ChatClientBuilder.ConfigureOptions` pattern for SDKs that don't bake modelId |
| Umbraco.AI.Google | Async model resolution (`CreateClientAsync`); source-generated regex |
| Umbraco.AI.OpenAI | Most capabilities (chat, embedding, speech-to-text); multiple model ID namespaces |
