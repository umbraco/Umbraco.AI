## Umbraco.AI.Cloudflare

Cloudflare AI provider for Umbraco.AI — chat with the models running on Cloudflare Workers AI, and use
Cloudflare's Clairic model to read typed values out of free text without prompting a chat model and
parsing the reply.

### Features

- **Chat capability** - Chat with any Workers AI Text Generation model through Cloudflare's
  OpenAI-compatible endpoint. The model list is read from your account's model search, so the model
  picker is populated (Cloudflare has no `/models` route on its OpenAI-compatible API). Tool calling
  depends on the model you choose; pick one that supports function calling to use agents and Copilot.
  Requests are reshaped to what Workers AI accepts (text content as a plain string, an empty `content` on
  tool-call messages), so multi-step tool conversations work. Workers AI applies a small output limit when a
  request sets no `max_tokens` (256 in practice), and reasoning models such as `gpt-oss-20b` spend part of it
  thinking, so set **Max tokens** on the profile (for example 4096 or more) to avoid cut-off answers.
- **Extraction capability** - Read text, number, date, time, duration and list values out of the same
  text in a single call
- **Clairic model** - A single model (`@cf/cloudflare/clairic`) tuned for extraction
- **Custom Endpoints** - Support for proxy servers or alternative endpoints
- **AI Gateway** - Optionally route chat and extraction through a [Cloudflare AI Gateway](https://developers.cloudflare.com/ai-gateway/) to see requests, tokens and cost in its analytics and logs. Set the gateway ID. The API token needs the **AI Gateway: Run** permission as well as Workers AI, and it must not use Client IP address filtering, because the gateway calls Workers AI from Cloudflare's own network and an IP allow-list rejects it (error `10000`). With AI Gateway: Run the API token also authenticates an authenticated gateway; a separate gateway token is only needed when it lacks that permission

### Requirements

- Umbraco CMS 17.0.0+
- Umbraco.AI 17.0.0+
- .NET 10.0
- Cloudflare account ID and API token
- For the Extraction capability only: the `Umbraco:AI:Experimental:Extraction` feature flag enabled

> **Experimental:** the Extraction capability is marked `[Experimental("UMBRACOAI_EXTRACTION")]` in
> Umbraco.AI.Core. Its shape may change while still being validated.
