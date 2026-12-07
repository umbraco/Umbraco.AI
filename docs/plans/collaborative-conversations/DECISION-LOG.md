# Decision Log

## feature-explore

- **2026-12-07** — Several members can write into one conversation. This reverses the
  `share-conversations` non-goal "multi-writer / collaborative editing", which was out of scope
  for read-only sharing only, not ruled out for good.
- **2026-12-07** — Only the owner of a chat or project can add people. Members can't invite others.
- **2026-12-07** — Members see every attached context, resource and tool, but each run uses only
  the sender's permissions. Killed: runs using the owner's permissions on members' behalf.
- **2026-12-07** — Sharing a project shares every chat started in it automatically.
- **2026-12-07** — Check core's SignalR server events before adding our own channel (user's ask);
  the finding that `ServerEvent` has no payload is in BRIEF.md's Unknowns for `feature-design`.
