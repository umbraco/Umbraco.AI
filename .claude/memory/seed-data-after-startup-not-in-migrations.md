---
name: seed-data-after-startup-not-in-migrations
description: A package migration must not save entities through the services; record a cutoff in the migration and do the save in a startup handler
type: gotcha
---

When an upgrade needs to change saved agents, prompts or other entities, **don't save them through
the services inside a package migration step**. Make the step only record a cutoff (a UTC time in a
key-value entry). Then a handler on `UmbracoApplicationStartedNotification` (runtime level `Run`, not
on a subscriber server) saves the items created at or before the cutoff through the services, and
marks the work done.

**Why:** services publish notifications that may fail in a migration context, and the saved
notification is what makes Umbraco Deploy rewrite an item's artifact. Saving with SQL instead
skips that, so the next deployment to live wipes the change. Package migrations can also be set not
to run unattended. A plain "done" flag isn't enough: a fresh install also runs the migration, and
items created between install and the next restart would then be changed too. The cutoff leaves
anything newer alone.

The knowledge set upgrade seed (v19) is the worked example: `RecordAgentKnowledgeSetSeed` /
`RecordPromptKnowledgeSetSeed` record the cutoff, and handlers derived from
`AIKnowledgeSetSeedNotificationHandlerBase<TItem>` do the save. `AddAISectionToAdminGroup` avoids
services for the same reason.

**How to apply:**
- If the pass can't run at all, log it and retry on the next start.
- If only some items fail to save, still mark the work done, and log each failure with its id.
  Retrying can't tell "never changed" from "changed back on purpose".
- On a load-balanced site several servers may run it at once. Skip items already done, so the
  worst case is an extra version entry.

Related: [[knowledge-sets-opt-in]].
