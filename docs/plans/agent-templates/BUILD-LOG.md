# Build Log

## 02-12-2026: Phase 1, templates defined and listed

Built on `claude/peaceful-archimedes-hzazkb`, stacked on PR #848 (per-agent knowledge sets).

**Environment.** v19 needs the .NET 11 SDK (`global.json` pins `11.0.100`). It isn't in apt, and the
session's default network blocked `builds.dotnet.microsoft.com`, so the session moved onto the
"Umbraco.AI" cloud environment (which allows it) and installed with `dotnet-install.sh --jsonfile
global.json`. The repo's `setup-web-environment.sh` didn't detect this container as a web session and
did nothing.

**Changes from the plan**

- The list endpoint is `GET /agent/templates`, beside `GET /agent/workflows` on the same controller
  route, and maps inline like workflows. The plan had `GET /agent-templates` with its own folder and
  map definition.
- Warnings live in `IAIAgentTemplateValidator` (public interface, internal implementation), not on
  the collection. The collection only gets its items from a factory, so it can't reach the tool and
  knowledge collections. Warnings are cached per template in a `ConditionalWeakTable`.
- `AIAgentService.MaxStarterPrompts` and `MaxStarterPromptLength` went from `private` to `internal`,
  so the validator uses the same limits as the service.
- Added a check the plan didn't list: starter prompts longer than 200 characters.
- `ReadEmbeddedResource<T>` is a static generic method rather than an instance helper, so a template
  can read its instructions once into a static field.
- The demo sample includes a small demo knowledge set (`demo-seo-guidelines`), since #848 is
  already there.

**Verification**

- `dotnet build Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`: succeeded.
- `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`: 540 unit and 87 integration tests passed,
  13 of them new (`Templates/`).
- `dotnet format --verify-no-changes` on the changed files: clean.
- The seed file is only compiled inside a generated demo site, so the two new demo classes were
  compiled in a scratch project against `Umbraco.AI.Agent.Core`: succeeded.
- Not done: the manual demo-site checks. The demo site wasn't run in this session.
