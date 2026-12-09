---
name: test-run-overrides-record
description: A new test run override becomes a property on AITestRunOverrides, never another overload; test versioning doesn't snapshot profile, contexts, knowledge sets or variations
type: decision
---

Test run overrides travel through `IAITestFeature`, `IAITestRunner` and `IAITestService` as one
`AITestRunOverrides` record (init-only, nullable properties). **Add the next override as a new
property on that record.** Never add another positional parameter or overload. The shortcut
overloads that take only IDs or tags and a cancellation token run with `AITestRunOverrides.None`.

**Why:** v19 had to add knowledge sets as an override. The overrides were positional parameters
on public interfaces, so adding one broke every implementer and caller and needed a round of
obsoleted overloads. The old overloads proxy to the new ones and say "Will be removed in v21.".
With a record, the next override is additive. It is init-only, not positional, because a new
constructor parameter would be a breaking change again.

**Also standing:** `AITestVersionableEntityAdapter` doesn't snapshot a test's profile, contexts,
knowledge sets or variations, so a rollback resets them. Knowledge sets follow the contexts rule
here, not their own.

**How to apply:** when adding a test override, add a property, map it in the Management API run
models, and apply it in `AITestRunner`. Don't touch the interface signatures.

**Revisit when:** test versioning is fixed to cover profile, contexts and variations. Add knowledge
sets in the same change.

Related: [[knowledge-sets-opt-in]].
