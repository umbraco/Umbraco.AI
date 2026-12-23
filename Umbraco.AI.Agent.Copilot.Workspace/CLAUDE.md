# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

> **Note:** This is the Umbraco.AI.Agent.Copilot.Workspace add-on package. See the [root CLAUDE.md](../CLAUDE.md) for shared coding standards, build commands, and repository-wide conventions that apply to all packages.

## Package Overview

Copilot Workspace is a full backoffice **section** (not a sidebar panel) providing a broad-scope, system-wide AI chat with **persisted conversations** and **projects** (named containers grouping conversations plus reusable context attachments). It complements the contextual `Umbraco.AI.Agent.Copilot` sidebar under a shared Copilot brand — Workspace is unscoped (not tied to a section/entity), while the sidebar Copilot is contextual to whatever the editor is working on.

Its durable conversation/project persistence is deliberately split into reusable, host-agnostic `Umbraco.AI.Agent.Conversations.*` sub-packages (see Project Structure below) so another product could host the same CRUD layer under a different section/policy in future — the Conversations assemblies carry no knowledge of which product hosts them.

### Build Commands

```bash
# Build the .NET solution
dotnet build Umbraco.AI.Agent.Copilot.Workspace/Umbraco.AI.Agent.Copilot.Workspace.slnx

# Build frontend assets (from repository root)
npm run build:copilot-workspace

# Watch frontend during development
npm run watch:copilot-workspace

# Run frontend tests
npm run test:copilot-workspace
```

### Testing

```bash
# Run all .NET tests
dotnet test Umbraco.AI.Agent.Copilot.Workspace/Umbraco.AI.Agent.Copilot.Workspace.slnx

# Run specific test project
dotnet test Umbraco.AI.Agent.Copilot.Workspace/tests/Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit/Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.csproj
```

## Project Structure

Two product families live in this one package directory:

| Project                                                | Purpose                                                                                                                                                                                                                         |
| ------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Umbraco.AI.Agent.Conversations.Core`                  | Host-agnostic conversation/project domain models and services                                                                                                                                                                   |
| `Umbraco.AI.Agent.Conversations.Persistence`           | EF Core DbContext, entities, and repository implementations                                                                                                                                                                     |
| `Umbraco.AI.Agent.Conversations.Persistence.SqlServer` | SQL Server migrations                                                                                                                                                                                                           |
| `Umbraco.AI.Agent.Conversations.Persistence.Sqlite`    | SQLite migrations                                                                                                                                                                                                               |
| `Umbraco.AI.Agent.Conversations.Web`                   | Host-agnostic Conversations/Projects CRUD controllers (no `[MapToApi]`, no policy — see below)                                                                                                                                  |
| `Umbraco.AI.Agent.Copilot.Workspace.Core`              | Workspace-specific domain: section alias, authorization policy, the Workspace `AIAgentSurface`, content migrations                                                                                                              |
| `Umbraco.AI.Agent.Copilot.Workspace.Web`               | Workspace-specific Management API: AG-UI stream controller, file endpoints, and the application-model convention that binds the host-agnostic Conversations controllers into this product's OpenAPI document and section policy |
| `Umbraco.AI.Agent.Copilot.Workspace.Web.StaticAssets`  | TypeScript/Lit frontend (the backoffice section itself)                                                                                                                                                                         |
| `Umbraco.AI.Agent.Copilot.Workspace.Startup`           | Umbraco Composer for auto-discovery and DI registration                                                                                                                                                                         |
| `Umbraco.AI.Agent.Copilot.Workspace`                   | Meta-package that bundles all components                                                                                                                                                                                        |

**Why Conversations is split out from Copilot.Workspace:** `ConversationsManagementControllerBase` and its controllers carry no `[MapToApi]`, no named JSON options, and no section `[Authorize]` of their own — the hosting product (Copilot Workspace today) binds all of that at runtime via an `IApplicationModelConvention`. This is what lets the Conversations web layer be reused under a different host later without touching its code.

## Key Concepts

### Conversations and Projects

- **`AIConversation`** — a persisted conversation (also the AG-UI `threadId`). Carries an optional `ProjectId`, the owning user's key, an optional `AgentIdOrAlias` (null uses "Auto"), an optional profile override, and conversation-scoped `ContextIds`/resources that stack on top of the owning project's.
- **`AIProject`** — a named container grouping conversations plus reusable context attachments (`ContextIds` referencing existing `AIContext` entities, and its own directly-attached `Resources`). Optional custom `Instructions` are injected into every chat in the project. A project is private until its owner shares it (see "Project sharing" below).
- Persistence is **M.E.AI-agnostic**: messages are stored with serialized string content; `ConversationChatHistoryProvider` maps between stored messages and M.E.AI `ChatMessage`s at runtime.

### The Workspace Agent Surface

`CopilotWorkspaceAgentSurface` (`Umbraco.AI.Agent.Copilot.Workspace.Core.Surfaces`) registers the `copilot-workspace` surface id with `SupportedScopeDimensions = []` — deliberately empty, since the Workspace is unscoped. Agents opt in to appearing in Workspace purely via their `SurfaceIds`, not via any section/entity scope.

### Authorization

`CopilotWorkspaceAuthorizationPolicies.SectionAccessCopilotWorkspace` lives in `*.Core` (a plain string constant) specifically so both the Workspace stream/file controllers _and_ the reused Conversations CRUD controllers can reference the same policy — section access gates the stored corpus, not just the UI.

## Management API

Root path: `/umbraco/ai/management/api` (shared OpenAPI document convention — one document per product, named via `CopilotWorkspaceConstants.ManagementApi.ApiName = "ai-copilot-workspace-management"`).

**Conversations** (`/v1/conversations`, route segments owned by `ConversationsManagementApiConstants`):

| Method | Endpoint                                       | Description                                                                                                     |
| ------ | ---------------------------------------------- | --------------------------------------------------------------------------------------------------------------- |
| GET    | `/conversations`                               | List conversations                                                                                              |
| GET    | `/conversations/{id}`                          | Get conversation by id                                                                                          |
| POST   | `/conversations`                               | Create conversation                                                                                             |
| PUT    | `/conversations/{id}`                          | Update conversation                                                                                             |
| DELETE | `/conversations/{id}`                          | Delete conversation                                                                                             |
| GET    | `/conversations/{id}/messages`                 | Get conversation messages                                                                                       |
| DELETE | `/conversations/{id}/messages/after-last-user` | Truncate messages after the last user turn                                                                      |
| POST   | `/conversations/{id}/stream-agui`              | Stream an AG-UI run for this conversation (Workspace-specific, not part of the reusable Conversations assembly) |

`GET /conversations` takes these, all optional. It only ever narrows what the caller can already see, so a
`projectId` they have no access to gives an empty page.

| Parameter         | Meaning                                                                          |
| ----------------- | -------------------------------------------------------------------------------- |
| `projectId`       | Only chats in this project                                                       |
| `search`          | Title or message content                                                         |
| `filter`          | Title only; `%`, `_` and the like are plain characters                           |
| `includeArchived` | Include chats archived for everyone, or by the caller for themselves             |
| `startedByMe`     | Only chats the caller started, or was handed                                     |
| `orderBy`         | `lastActivity` (default), `name` or `created`                                    |
| `orderDirection`  | `Ascending` or `Descending`; left out, A to Z by name and newest first otherwise |
| `skip`, `take`    | Paging; ties end on the id, so pages never overlap                               |

`GET /conversations/{id}/shares` is for the owner and collaborators; changing shares stays the owner's.

### Pins and archiving

Pins are each person's own. A chat can be archived for one person, or (by its owner) for everyone. Each row
is in `umbracoAIConversationsUserState`; "archived for everyone" is the chat's `IsArchived`. A chat response's
`isPinned` is the caller's, `isArchived` is either kind, and `isArchivedForEveryone` says it is the shared one.
`shared-view` and `shared-with-me` carry the same three; `shared-with-me` takes `includeArchived`.

| Method      | Endpoint                         | Who            | Description                                     |
| ----------- | -------------------------------- | -------------- | ----------------------------------------------- |
| PUT, DELETE | `/conversations/{id}/pin`        | Anyone reading | Pin or unpin for the caller                     |
| PUT, DELETE | `/conversations/{id}/archive/me` | Anyone reading | Archive or restore for the caller               |
| PUT, DELETE | `/conversations/{id}/archive`    | Owner (403)    | Archive or restore for everyone (and the owner) |

`PUT /conversations/{id}` pins for the caller. Its `isArchived` is compared with what the caller sees: the
same changes nothing, newly true archives for everyone, newly false restores for everyone and the caller.

`stream-agui` is for the owner and collaborators, one reply at a time: 409 (with `activeRunUserKey` and
`activeRunUserName`) while one runs. A run is all the sender's: their agents, tools, memory and approvals, so
answering someone else's approval is 403. `messages/after-last-user` is for the owner, or the collaborator who
sent the last user message (403 otherwise, 409 while a reply runs).

A tool call waiting for approval stays open while others post. Only the asker's own new message (or answering
only some of one reply's calls) cancels it. The model gets a stand-in "still waiting" result for it, which is
never stored or sent. A request is closed for good, by a mark on the stored request, when its approved tool
starts (written before it runs), when it is denied, when the same action starts elsewhere, or when its asker can no longer send.
For the last, commit the change first and then close (`DbContextApprovalExtensions`), one chat per
transaction: closing inside the change deadlocks on a busy SQL Server.
`messages` and Live/Collaborative shared reads list each message's `toolApprovals`; snapshots don't.

**Projects** (`/v1/projects`):

| Method | Endpoint         | Description       |
| ------ | ---------------- | ----------------- |
| GET    | `/projects`      | List projects     |
| GET    | `/projects/{id}` | Get project by id |
| POST   | `/projects`      | Create project    |
| PUT    | `/projects/{id}` | Update project    |
| DELETE | `/projects/{id}` | Delete project    |

### Project sharing

A project is shared as `Live` (the recipient reads it and every chat in it: a Viewer) or `Collaborative`
(they also start and post in chats and attach things: a Collaborator). `Snapshot` is refused, as there is no
one message to stop at. Everyone added sees every chat in the project, older ones included.

| Method | Endpoint                          | Who                 | Description                                     |
| ------ | --------------------------------- | ------------------- | ----------------------------------------------- |
| GET    | `/projects/shared-with-me`        | Anyone              | Projects shared with the caller                 |
| POST   | `/projects/{id}/shares`           | Owner               | Share, or change someone's role                 |
| GET    | `/projects/{id}/shares`           | Owner, Collaborator | Who it is shared with                           |
| DELETE | `/projects/{id}/shares/{userKey}` | Owner               | Remove one person                               |
| DELETE | `/projects/{id}/shares`           | Owner               | Stop sharing                                    |
| DELETE | `/projects/{id}/shares/me`        | Member              | Leave                                           |
| PUT    | `/projects/{id}/owner`            | Owner               | Hand over to a Collaborator, optionally leaving |
| PUT    | `/projects/{id}/attachments`      | Owner, Collaborator | Replace contexts and resources                  |

`GET /projects/{id}` is open to Viewers too. A chat stays with its project: when its starter stops being a
Collaborator there, the project's owner gets the owner's controls on it (except hand over and moving it out)
until they are added back. Project responses carry `ownerName`, and chat responses `startedByUserKey` and
`startedByName`; `hasActiveShares` is true only for the owner.

## Database Migrations

Two independent EF Core migration sets:

- **Conversations/Projects data** (`Umbraco.AI.Agent.Conversations.Persistence.{SqlServer,Sqlite}`) — prefix `UmbracoAIConversations_`.
- **Umbraco content migrations** (`Umbraco.AI.Agent.Copilot.Workspace.Core/Migrations/CopilotWorkspaceMigrationPlan.cs`) — e.g. `AddCopilotWorkspaceSectionToAdminGroup`, run via Umbraco's own migration runner (not EF Core) to grant section access on install.

```bash
# SQL Server
dotnet ef migrations add UmbracoAIConversations_<MigrationName> \
  -p Umbraco.AI.Agent.Copilot.Workspace/src/Umbraco.AI.Agent.Conversations.Persistence.SqlServer \
  -c UmbracoAIConversationsDbContext \
  --output-dir Migrations

# SQLite
dotnet ef migrations add UmbracoAIConversations_<MigrationName> \
  -p Umbraco.AI.Agent.Copilot.Workspace/src/Umbraco.AI.Agent.Conversations.Persistence.Sqlite \
  -c UmbracoAIConversationsDbContext \
  --output-dir Migrations
```

## Frontend Architecture

Located in `src/Umbraco.AI.Agent.Copilot.Workspace.Web.StaticAssets/Client/`, npm package `@umbraco-ai/agent-copilot-workspace`:

```
src/
├── api/              # Generated OpenAPI client + hand-written core helpers
├── chat/             # Chat run/streaming integration
├── conversation/      # Conversation entity, entity-actions, modal, repository, workspace view
├── project/           # Project entity-actions, repository, workspace view
├── section/shell/     # The Copilot Workspace backoffice section shell
├── sidebar/menu/       # Section-local navigation (conversations/projects tree)
└── lang/               # Localization
```

Follows the same barrel-export registration pattern as every other Umbraco.AI frontend package — see [../.claude/memory/frontend-entry-points.md](../.claude/memory/frontend-entry-points.md).

## Key Namespaces

- `Umbraco.AI.Agent.Conversations.Core.Conversations` / `.Projects` — domain models and services (`AIConversation`, `AIProject`, `IAIConversationService`, `IAIProjectService`)
- `Umbraco.AI.Agent.Conversations.Web.Api.Management` — host-agnostic Conversations/Projects CRUD controllers
- `Umbraco.AI.Agent.Copilot.Workspace.Core.Authorization` — `CopilotWorkspaceAuthorizationPolicies`
- `Umbraco.AI.Agent.Copilot.Workspace.Core.Surfaces` — `CopilotWorkspaceAgentSurface`
- `Umbraco.AI.Agent.Copilot.Workspace.Web.Api.Management.Stream` — AG-UI stream controller + runtime context builders

## Target Framework

- .NET 10.0 (`net10.0`)
- Uses Central Package Management (`Directory.Packages.props`)
- Nullable reference types enabled

## Dependencies

- Umbraco CMS 18.x
- Umbraco.AI 18.x
- Umbraco.AI.Agent 18.x
- Entity Framework Core 10.x
