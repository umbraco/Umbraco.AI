---
name: ai-permissions-model
description: How AI rights and agent/prompt user group limits work, and the rules any new AI area, endpoint or entity must follow
type: decision
---

**Decision:** AI access has two layers, shipped as granular permissions (#779 on v18, #804 on v17,
#805 on v19; released 18.9.0 / 17.9.0 on 02-12-2026).

- **Area rights** are CMS fallback permissions on the user group (`entityUserPermission` +
  `IReadOnlyUserGroup.Permissions`), named `Uai.<Area>.<Action>` (e.g. `Uai.Connection.Manage`).
  One right per area covers create, edit and delete; Audit log and Analytics are view-only.
  Rejected: our own rights table and screen, which would duplicate the CMS user group screen.
- **Agent and prompt limits** ("who can use it") are a list of user group keys stored on the item.
  An empty list means everyone. A deleted group stays in the list and matches no one (removing it
  could turn a one-group limit into "everyone"). Rejected: CMS granular permissions
  (`umbracoUserGroup2GranularPermission`), whose foreign key to `umbracoNode` can't hold an
  agent's or prompt's key.
- **One checker.** Every check goes through the internal `AIPermissionService` in Umbraco.AI.Core.
  Management API writes use one authorization policy per right (`ManageConnectionsAI` …), named in
  `AIAuthorizationPolicies` (Umbraco.AI.Web). On v19 these policies accept both the bearer token and the
  backoffice cookie, as CMS 19's own do (`AIAuthorizationPolicies.Register` / `AddPermissionPolicy`),
  so add-on policies registered the same way get both schemes. Limits are checked inside `IAIAgentService` and
  `IAIPromptService`, so every caller gets them.
- **Upgrade grants everything** to groups that already have the AI section, so no one loses access.
  Rejected: "no rights ticked = full access", where un-ticking the last right grants everything.
- **Changing a group list** follows the CMS rule for assigning user groups: a non-admin can only
  add or remove groups they belong to, on an item they can already use. The same applies to an
  agent's per-group tool rules and to rollback.
- **Automate** runs an agent as the workspace's service account, not the person who built the
  automation. With no service account, an agent with a limit is refused (fail closed).
- **Deploy** maps user groups by alias, since custom group keys differ per site.

**How to apply:**
- A new AI area gets its own `Uai.<Area>.<Action>` right, a policy, an upgrade step that grants it to
  groups with the AI section, and the same condition on its workspace and collection manifests.
  Read endpoints stay open for pickers.
- To split a right later (e.g. Manage into Create/Update/Delete), add verbs plus an upgrade step
  that grants them to groups that had the old one.
- New endpoints or tools that act on an AI entity check through `AIPermissionService`, never their
  own logic.
- Add-ons reach `AIPermissionService` through `InternalsVisibleTo`, so their Core floors must
  never be lowered (see `inter-product-ranges-stay-paired`).
