# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

> **Note:** This is the Umbraco.AI.Cloudflare provider package. See the [root CLAUDE.md](../CLAUDE.md) for shared coding standards, build commands, and repository-wide conventions that apply to all packages.

## Build Commands

```bash
dotnet build Umbraco.AI.Cloudflare.slnx
dotnet test Umbraco.AI.Cloudflare.slnx
```

## Architecture Overview

Umbraco.AI.Cloudflare is a provider plugin for Umbraco.AI that connects Cloudflare Workers AI. It exposes
a Chat capability (any Text Generation model), an Embedding capability (any Text Embeddings model) and the
experimental Extraction capability (Cloudflare's
Clairic model, purpose-built for extracting typed values from text).

**Chat** (`CloudflareChatCapability`) uses the official OpenAI client against Workers AI's OpenAI-compatible
route, `{Endpoint}/accounts/{AccountId}/ai/v1`, authenticated with the Cloudflare API token. Cloudflare has no
`/models` route there, so the model list comes from the account's model search
(`ai/models/search?task=Text Generation`, paged and cached for an hour) in `CloudflareProvider.GetChatModelIdsAsync`.
A failed lookup throws with Cloudflare's message, so "Test connection" reports why.

**Embedding** (`CloudflareEmbeddingCapability`) extends `AIEmbeddingCapabilityBase<CloudflareProviderSettings>` and
uses the same OpenAI client against the same route (`GetEmbeddingClient(model).AsIEmbeddingGenerator()`). Its models
come from the same model search with the `Text Embeddings` task (`GetEmbeddingModelIdsAsync`); chat and embedding
lists are cached under separate keys. Dimensions is declared unsupported in `GetSettingsSupport`: Workers AI accepts
the parameter but ignores it (checked against bge-m3, which returns 1024 floats regardless). `encoding_format: base64`
is likewise ignored and floats come back, which the OpenAI client parses. With a `GatewayId`, embeddings go to
`{GatewayEndpoint}/{AccountId}/{GatewayId}/compat` with the model as `workers-ai/{modelId}`
(`CloudflareApi.BuildEmbeddingUri` / `GetEmbeddingModelName`), because the gateway's `workers-ai/v1/embeddings` route
answers 401.

Model search, the connection check and Extraction call Cloudflare directly over HTTP (`IHttpClientFactory` +
`System.Text.Json`), the same approach `Umbraco.AI.TypeSafe` uses.

### Project Structure

| Project                 | Purpose                                               |
| ----------------------- | ----------------------------------------------------- |
| `Umbraco.AI.Cloudflare` | Provider, chat and extraction capabilities, client, and settings |

The test project (`tests/Umbraco.AI.Cloudflare.Tests.Unit`) fakes only the `HttpMessageHandler`, since
the client is hand-written wire mapping. It is listed in the root `Umbraco.AI.slnx`, which is what CI runs.

### Capabilities

**Chat** (`CloudflareChatCapability`) extends `AIChatCapabilityBase<CloudflareProviderSettings>`. Chat goes
through Workers AI's OpenAI-compatible route (`{Endpoint}/accounts/{AccountId}/ai/v1`, or the AI Gateway route
when `GatewayId` is set) with the official OpenAI client (`CloudflareProvider.CreateOpenAIClient`). Models come
from Cloudflare's model search (Text Generation), cached for an hour, because that API has no `/models` route.
The gateway token is sent only on inference requests, never on model search or the connection check.

**Extraction** (`CloudflareExtractionCapability`) extends `AIExtractionCapabilityBase<CloudflareProviderSettings>`.
The model list is a static `["@cf/cloudflare/clairic"]`, because Cloudflare's model search cannot tell
Clairic apart from other models. Every file touching the extraction types carries a per-file
`#pragma warning disable UMBRACOAI_EXTRACTION`, never a project-wide `NoWarn`.

### Settings

`AccountId` (required), `ApiToken` (required, `IsSensitive = true`), `Endpoint` (default
`https://api.cloudflare.com/client/v4`), and the optional AI Gateway settings `GatewayId`,
`GatewayToken` (`IsSensitive = true`, sent as `cf-aig-authorization`) and `GatewayEndpoint` (default
`https://gateway.ai.cloudflare.com/v1`).

With a `GatewayId`, chat and extraction go through `{GatewayEndpoint}/{AccountId}/{GatewayId}/workers-ai`
(`CloudflareApi.BuildInferenceUri`) instead of the account's Workers AI routes. Model search and the connection
check always call the Cloudflare API, because the gateway does not proxy them.

The API token used through a gateway needs Workers AI Read/Write and AI Gateway: Run, and must not use Client IP
address filtering: the gateway forwards to Workers AI from Cloudflare's network, so an allow-list fails with error
`10000` "Authentication error". With AI Gateway: Run the API token also satisfies an authenticated gateway, so
`GatewayToken` is only needed when it lacks that permission.

## Dependencies

- Umbraco CMS 17.x
- Umbraco.AI 17.x

## Provider Discovery

Auto-discovered via `[AIProvider("cloudflare", "Cloudflare")]` and assembly scanning during Umbraco startup.
