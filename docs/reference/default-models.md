# Provider default models

Each provider capability has a default model. It is used only when a caller asks for a client
without naming a model. Profiles always name their own model, so they never use it.

Providers retire models often. When a default is retired, every caller that leans on it breaks
(see [#846](https://github.com/umbraco/Umbraco.AI/issues/846)). So the defaults need checking
on a schedule.

## Check every month

1. For each row below, open the provider's deprecations page.
2. If the default is retired, or has a shutdown date, change it to the newest model in the line
   the provider names as its replacement. If the provider names none, pick the provider's own
   recommended model for the same job.
3. Where you have a key, confirm the new ID is in the provider's live model list.
4. Update "Last checked" below, on every active version line.

| Provider | Capability | Default | Deprecations page |
|----------|------------|---------|-------------------|
| OpenAI | Chat | `gpt-6-luna` | https://developers.openai.com/api/docs/deprecations |
| OpenAI | Embedding | `text-embedding-3-small` | same |
| OpenAI | Image generation | `gpt-image-2.6-sunburst` | same |
| OpenAI | Speech to text | `gpt-transcribe` | same |
| Anthropic | Chat | `claude-sonnet-5-5` | https://platform.claude.com/docs/en/about-claude/model-deprecations |
| Microsoft Foundry | Chat | `gpt-5.1` | https://learn.microsoft.com/en-us/azure/ai-foundry/openai/concepts/model-retirements |
| Microsoft Foundry | Embedding | `text-embedding-3-small` | same |
| OpenRouter | Chat | `openai/gpt-6-luna` | the upstream provider's page |
| DeepSeek | Chat | `deepseek-flash` | https://api-docs.deepseek.com/updates/ |
| Mistral | Chat | `mistral-large-latest` | https://docs.mistral.ai/getting-started/models/ |
| Mistral | Embedding | `mistral-embed` | same |
| Moonshot | Chat | `kimi-k3` | https://platform.kimi.ai/docs/models.md |
| Z.AI | Chat | `glm-4.5` | https://docs.z.ai/release-notes/new-released.md |
| Alibaba | Chat | `qwen-plus` | https://www.alibabacloud.com/help/en/model-studio/models |
| Alibaba | Embedding | `text-embedding-v4` | same |
| Together AI | Chat | `moonshotai/Kimi-K3.1-Pro` | https://docs.together.ai/docs/deprecations |
| Together AI | Embedding | `BAAI/bge-large-en-v1.5` | same |
| Fireworks AI | Chat | `accounts/fireworks/models/llama-v3p3-70b-instruct` | https://fireworks.ai/models |
| Fireworks AI | Embedding | `accounts/fireworks/models/qwen3-embedding-8b` | same |
| Hugging Face | Chat | `openai/gpt-oss-120b` | https://huggingface.co/openai/gpt-oss-120b |
| Cloudflare | Extraction | `@cf/cloudflare/clairic` | https://developers.cloudflare.com/workers-ai/models/ |
| TypeSafe | Decision | `jev-latest` | the TypeSafe docs |

Find them in code with `grep -rn 'const string Default.*Model' --include='*.cs' */src`. Each
capability must also return its default from `DefaultModelId`, so Core can drop the settings
that model rejects when a caller names no model.

Google has no fixed default: it picks one from the live model list, so it isn't listed here
and Core can't check settings for it when no model is named.

**Last checked:** 14-12-2026

## Open at the last check

- Together AI retired `BAAI/bge-large-en-v1.5` on 06-02-2026 and has no serverless embedding
  model to replace it.
- Not confirmed from public docs: Z.AI `glm-4.5`, Fireworks `llama-v3p3-70b-instruct`
  (serverless), Hugging Face `openai/gpt-oss-120b`.
