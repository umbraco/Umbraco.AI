> [!NOTE]
> **Work in progress.** This draft opened when the build started. The full description
> replaces this one when the build ends. Comment here to steer the work.

Moves Umbraco AI's Decision capability off its own client, question and answer types onto Microsoft.Extensions.AI's new `IDecisionClient`, and adds OpenAI as a second Decision provider plus image input. M.E.AI 11.1.0 now ships these types, so ours only duplicate them and make provider authors convert between two models.

**Tasks:** [PLAN.md](https://github.com/umbraco/Umbraco.AI/blob/v19/topic/decision-meai-client/docs/plans/decision-meai-client/PLAN.md), ticked as each one passes review.

> Note: T2 breaks the build until T12 lands, so CI on this draft stays red until then.
