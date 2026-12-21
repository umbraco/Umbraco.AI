# Memory index

One line per file in this folder, newest relevant first. See `README.md` for the format.

- [Short Ids for Models](short-ids-for-models.md) — tools that list entities to a model show the shortest unique Guid prefix (min 8), map back within the run, refuse ambiguous ids; `AIShortIdMap`
- [Notifications for Extension Points](notifications-for-extension-points.md) — when designing an extensible API, proactively propose matching `*ing`/`*ed` notifications; cheap and an easy extension route
- [Backported Migrations Reuse IDs](backported-migrations-reuse-ids.md) — copy a ported EF migration with its original ID; regenerating it breaks v17→v18 upgrades (duplicate column). Diff migration file names across `vN/dev` before merging
- [Custom AG-UI Implementation](custom-agui-implementation.md) — why `Umbraco.AI.AGUI` is hand-built rather than reusing Microsoft Agent Framework's (internal-only) AG-UI types
- [Provider-Hosted Tools Deferred](provider-hosted-tools-deferred.md) — MEAI hosted web search/code interpreter/remote MCP deferred until concrete demand; revisit triggers listed
- [Vector Store Abstraction](vector-store-abstraction.md) — keep custom `IAIVectorStore` over `Microsoft.Extensions.VectorData`; adapter (not replace) is the path for external backends later
- [Plan-Folder Docs Are Snapshots](plan-doc-architecture-spec-are-snapshots.md) — `BRIEF.md`/`ARCHITECTURE.md`/`SPEC.md` describe current state only; revision history belongs in `DECISION-LOG.md`
- [Frontend Entry-Point Architecture](frontend-entry-points.md) — which of the five Client-package entry points (`manifests.ts`/`app.ts`/`exports.ts`/`index.ts`/`internal-components.ts`) a new export belongs in
- [OTel test shared ActivitySource](otel-test-shared-activity-source.md) — filter ActivityListener captures by span name; all capability middleware share the "Umbraco.AI" source
- [Provider contract checks inside tracking](provider-contract-checks-inside-tracking.md) — reject bad provider responses inside tracking (error classifier), caller input outside it
- [Controller ctor change keeps obsolete](controller-ctor-change-keep-obsolete.md) — new controller dependency: keep old ctor [Obsolete], mark new one [ActivatorUtilitiesConstructor]
- [Polymorphic response DeclaredType](polymorphic-response-declared-type.md) — Ok(derived) drops "$type" on root polymorphic responses; set DeclaredType to the base
- [Inter-Product Ranges Stay Paired](inter-product-ranges-stay-paired.md) — `Directory.Packages.props` (.NET) and root `package.json`'s `peerDependencyVersions` (npm) are parallel structures; a version floor change outside `/release-prepare` must update both
- [Consumers don't copy Core validation](consumers-dont-copy-core-validation.md) — add-ons map Core's ArgumentException instead of re-implementing its bounds
- [EF atomicity test fails last statement](ef-atomicity-test-fail-last-statement.md) — EF sends deletes before updates; a rollback test must fail the statement sent last
- [AI permissions model](ai-permissions-model.md) — area rights are CMS fallback permissions `Uai.<Area>.<Action>`; agent/prompt group limits stored on the item; one internal `AIPermissionService`
- [Knowledge sets are opt-in](knowledge-sets-opt-in.md) — from v19 a set reaches a run only when assigned to the agent, prompt or test (or passed from code); attaches where contexts do
- [Seed data after startup, not in migrations](seed-data-after-startup-not-in-migrations.md) — a package migration records a cutoff; a startup handler saves through the services so Deploy sees it
- [Test run overrides record](test-run-overrides-record.md) — a new test run override is a property on `AITestRunOverrides`, never another overload
- [Decision on M.E.AI IDecisionClient](decision-on-meai-decision-client.md) — experimental MEAI001 types; pipeline wraps them; provider ArgumentException → InvalidRequest
