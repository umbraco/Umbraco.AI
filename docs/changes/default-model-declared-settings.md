# Enforce declared settings on a capability's default model

Branch `v18/topic/fix-openai-image-default-model`, cut from `v18/dev`. Folded into PR #870.
Source: review of #870 / #872 (asked in chat).

## Problem

Core removes settings a model rejects (temperature, top_p and similar) before a request goes
out. It can only do that when it knows the model. When a caller creates a client without a
model ID, the provider falls back to its default model, but Core never learns which one, so
nothing is removed.

#870 moved the OpenAI, Microsoft Foundry and OpenRouter chat defaults from `gpt-4o` (accepts
temperature) to reasoning models (`gpt-6-luna`, `gpt-5.1`) that reject it. A direct caller
that names no model and sets `Temperature` now gets a 400 where it used to get an answer.
Profiles always name a model, so they are not affected.

## Repro

1. Create an OpenAI chat client through `IAIChatCapability.CreateClientAsync(settings)` with no
   model ID.
2. Send a request with `ChatOptions.Temperature = 0.5`.
3. Expected: temperature removed, request succeeds. Actual: temperature sent, OpenAI rejects it.

As a unit test: a fake capability whose default model declares temperature unsupported; a
client created with no model ID must not pass `Temperature` to the inner client.

## Cause

- `Umbraco.AI/src/Umbraco.AI.Core/Providers/IAICapability.cs:457,517`: chat wrappers get the
  caller's `modelId`, which is null when none is named.
- `DeclaredSettingsChatClient.cs:70`: `options.ModelId ?? boundModelId` is null, so it returns
  the options untouched.
- Same cause, same fix: `DeclaredSettingsEmbeddingGenerator` (`:620,676`),
  `DeclaredSettingsSpeechToTextClient` (`:779,835`) and `DeclaredSettingsImageGenerator`
  (`:938,995`) all bind the caller's `modelId`. The Decision and Extraction wrappers don't use
  a model, so they are not affected.

## Approach

Add an additive, overridable member on the capability base classes (for example
`protected virtual string? DefaultModelId => null`) that says which model the capability
falls back to. Every Core site that builds a `DeclaredSettings*` wrapper binds
`modelId ?? DefaultModelId`, so the declaration check always has a model. Every provider with
a `Default*Model` const overrides it, and uses it in its own fallbacks so there is one source
of truth per capability. This fixes it once in Core for all providers and capability kinds,
and keeps working whenever a default changes, instead of each provider stripping settings
itself. Providers that override the new member need the Core version that adds it, so their
minimum `Umbraco.AI.Core` version is raised.

## Tasks

- [x] Core: add the default-model member to the capability bases and bind `modelId ?? default`
      in every `DeclaredSettings*` wrapper that uses a model (chat, embedding, speech to text,
      image). Unit test: no model ID → the default's unsupported settings are removed.
- [x] Providers: every capability with a `Default*Model` const overrides the member and uses it
      for its own fallback. Raise the providers' minimum `Umbraco.AI.Core` version to the next
      Core version so the pack builds against it.

## Out of scope

- Picking defaults from the provider's live model list (discussed, not chosen).
- Google: it picks its default from the live model list at runtime, so it can't declare one
  through `DefaultModelId`. A Google caller that names no model still gets no settings removed.
- Retired defaults not confirmed yet (Together AI embedding, Z.AI, Fireworks, Hugging Face).

## Decisions

Choices made during the build that this file left open. Dated, with who decided.

- 14-12-2026: Also bound modelId ?? DefaultModelId in the six CapabilitySettings* wrapper sites so ApplyCapabilitySettings sees the default model; no effect until a provider overrides DefaultModelId (change-build, task 1, agent)
- 14-12-2026: Raised the Umbraco.AI.Core floor to 18.10.0 in the root Directory.Packages.props and Umbraco.AI.Search/Directory.Packages.props rather than per-provider override files: Core ships in the same release and per-provider files would add ~14 near-identical files (change-build, task 2, agent)
- 14-12-2026: Commit scope is providers: the 14 product scopes do not fit the 100-char header limit (change-build, task 2, agent)

- 14-12-2026: Raise the Umbraco.AI.Core floor to 18.10.0 for every product in the root Directory.Packages.props, not per provider; Core ships in the same release (user)

## Follow-ups

## Log

Demo site: not used. No backoffice path creates a client without a model.

- Task 1: `7783fe700`. dotnet test Umbraco.AI.slnx: 2617 unit + 42 integration passed; 8 new tests red without the binds (6 fail) and green with; reviewer PASS round 1; no demo-site smoke (no backoffice path creates a client without a model)
- Task 2: `4d98f4829`. dotnet test Anthropic 84, Cloudflare 127, MicrosoftFoundry 69, OpenAI 158, TypeSafe 64 passed; 9 test-less providers and Umbraco.AI.slnx build; new OpenAI no-model test fails without override; reviewer PASS round 1; no demo-site smoke
