# Runtime context in the conversation timeline

> **Status:** Brief only. Agreed 01-12-2026 to fix properly after the next patch release, instead of
> patching it during the backlog run. Tracks [#824](https://github.com/umbraco/Umbraco.AI/issues/824).

## The problem

When an agent edits the page the editor has open, it can lose track of what it just did. In #824 the
agent added blocks, then saw a page that already had them, decided it had copied existing blocks, and
tried to "fix" that. The page ended up a mess.

The cause is where we put the **runtime context**: the snapshot of where the editor is right now (the
current page and its values, the section, the user). We send it as a system message, so it reads as
"before the conversation". But the snapshot is taken fresh for each request, which can be after the
agent's own edits. So the model sees the result of its work first, then the request that caused it.

```
What the model is shown today (after a frontend tool runs and the run resumes)

  system    agent instructions + AI Context items        (stable, cached)
  system    page snapshot  <- taken AFTER the edit        (volatile)
  user      "please add content blocks"
  assistant tool call: add blocks
  tool      blocks added
```

Proven on the live Anthropic API (investigation on #824, 01-12-2026): with the page context at the
top, Sonnet 4.6 reported 4 to 5 blocks when 3 were expected. With the context after the tool result,
it reported 3.

## Why the quick fixes are wrong

They each hide the symptom on some setups. None of them make the timeline true.

| Quick fix | Why not |
|---|---|
| Raise the Anthropic package floor to 12.41 (keeps a mid-chat system message in place) | Opus 4.5, 4.6, 4.7, Sonnet 4.6 and Haiku 4.5 reject a mid-chat system message with a 400. It would break every agent request on those models. v19 already moves system messages back to the top for that reason (`AnthropicSystemMessageHoistingChatClient`), so v19 has the bug too. |
| Turn the trailing system message into a user message, Anthropic only | Treats observed state as something the editor typed. Provider-specific. Still re-sent on every request. |
| Keep it in the system prompt, labelled "live, includes changes made in this chat" | Asks the model to reorder the timeline in its head. Untested, and fragile. |
| Use the in-place system message only on models that accept it | Needs a per-model list we would have to keep current. |

The problem isn't Anthropic. Any provider that lifts system messages to the top shows the model a
"before" that is really an "after".

## The direction

Treat the runtime context as part of the conversation's history, not the system prompt.

- **Take the snapshot once per editor turn,** when the editor sends a message, and attach it to that
  turn as context. Mark it clearly as context the backoffice supplied, not words the editor typed.
- **Don't re-take it when a run resumes** after a frontend tool or an approval within the same turn.
  The tool results already tell the model what changed, in order.
- **Keep the system prompt for what really is system level:** the agent's instructions and AI Context
  items. These stay in the stable, cached block.
- **Provider-neutral.** It goes through M.E.AI as ordinary messages, so every provider, model and SDK
  version sees the same order. No Anthropic-specific placement code.

```
What the model would be shown

  system    agent instructions + AI Context items        (stable, cached)
  user      [context] page snapshot at the start of this turn
            "please add content blocks"
  assistant tool call: add blocks
  tool      blocks added
```

A side benefit: earlier turns never change, so more of each request can come from the prompt cache.
Today the volatile block sits after the stable one and changes on every request.

## Who this affects

- Copilot (editor-side chat) and Copilot Workspace (stored chats). Both send runtime context.
- Any agent run that resumes after a frontend tool or an approval.
- The Prompt add-on also uses `SystemMessageParts` (`AIPromptService`). Prompts are single-shot, so
  they may not need the change. Check, don't assume.

## Open questions

1. **When is the snapshot actually rebuilt?** The code (`ScopedAIAgent.StageSystemMessageParts`,
   `AIAgentSystemMessageChatClient`) suggests once per HTTP request, so a resume after a frontend tool
   gets a fresh one. Confirm by watching it, before designing around it.
2. **Where does a stored turn keep its snapshot?** Copilot Workspace persists history
   (`ConversationChatHistoryProvider`). Today the volatile block is deliberately kept out of stored
   history. Storing it per turn changes that, and existing chats have no snapshots.
3. **How many snapshots to keep?** Long chats would carry one per turn. Options: keep only the latest
   in full and trim older ones to a one-line "was on page X". Trimming older turns changes the cached
   prefix, so weigh that against size.
4. **Which contributors are turn context and which are system level?** `UserContextContributor`,
   `SectionContextContributor`, `SerializedEntityContributor`, `SerializedElementContributor`,
   `ContextualEditingGuidanceContributor`, `DefaultSystemMessageContributor`. Editing guidance
   probably belongs in the system prompt; the entity snapshot belongs in the turn.
5. **How is the context marked** so models don't treat it as the editor's words, and so it renders
   (or stays hidden) correctly in Copilot's chat UI and in stored history?
6. **Public API.** Runtime context contributors are an extension point. A contributor may need to say
   whether its part is system level or turn context. Keep existing contributors working
   (`[Obsolete]` proxies per CLAUDE.md if any signature changes).
7. **Lines.** v17, v18 and v19 all have the bug. v19's system-message hoist
   (`AnthropicSystemMessageHoistingChatClient`) may become unnecessary.

## Related

- [#825](https://github.com/umbraco/Umbraco.AI/issues/825): the model is never told which cultures a
  page has, and the user's UI language sits in the same runtime context. Its fix adds cultures to the
  entity snapshot, so it touches the same block. Fix #825 first; it doesn't depend on this.
- #382 and PRs #389 / #390: split the stable and volatile blocks for prompt caching. This work
  revisits that split.
- #810 / #818: tool results must round-trip unchanged for Anthropic's thinking-block check. A turn's
  snapshot must also never change once sent, or the same check fails.

## Not in scope

- Changing what the entity snapshot contains (beyond #825's cultures).
- The Anthropic package version. Leave the floor as it is.

## Interim advice for site owners

Don't pin Anthropic 12.41 or newer as a workaround if you use Opus 4.5 to 4.7, Sonnet 4.6 or Haiku
4.5: every agent request will fail. On Opus 4.8 and the Claude 5 family it does help.
