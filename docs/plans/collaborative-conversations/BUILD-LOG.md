# Build log

Demo site: https://127.0.0.1:44301 · start: `cd demos/v18/Umbraco.AI.DemoSite && dotnet run --launch-profile DemoSite` · log: `/private/tmp/claude-501/s/573560283396/scratchpad/demo-site.log`

PR: https://github.com/umbraco/Umbraco.AI/pull/854 (draft, push after each finished task)

## Carried forward from reviews

- **From the final review, older than this branch (not fixed):** after a new message cancels an approval
  request, a reload shows the "Cancelled" tool chip twice. The server stores the rejected call again after the
  new message, and the client only drops repeats within one turn. `origin/v18/dev` does the same. A fix would
  match the repeated call to the denied one, without merging real calls that share an id.
- **From the final review, known limit:** a late approval now reaches the model after other people's later
  turns. If the model then asks for a second approval in that same reply, that one still reads as part of the
  other person's turn (`AIRunRequestFilter`). Not checked with a real model.

- **From T22, follow-ups (not scheduled):** the new share email wording needs product and legal review
  before release. Emails are English only. Structured log fields changed from `ConversationId` to
  `ItemKind` and `ItemId`. No test covers the "Untitled project" fallback. Sharing an empty chat as a
  Snapshot Viewer answers 400 (what the screen then shows was not checked). Not checked live: real SMTP
  and mail clients, a failed send, several recipients at once, SQL Server.
- **From T24, follow-ups (not scheduled):** in a chat archived for everyone, lowering a Collaborator to
  Viewer leaves the note's Move and Undo until it is rebuilt (the server refuses them). A discarded held note
  reads as "held for the owner to check" to others who can change the memory (the server would need to mark
  gone memories). A note whose memory the reader can't read shows "Removed". The share picker gives no memory
  warning if it opens before memories load. A Viewer of a project chat sees the chat's Memory section, empty.
  The empty Memory tab says "as you chat" to Viewers too. A Viewer raised to Collaborator keeps a read-only
  open chat until reload (R16, as noted under T18).
- **From T24, needs a decision:** a Collaborator can still edit and delete memory on a chat archived for
  everyone, as the server allows it and the owner keeps the actions too.
- **From T24, not checked live:** held-note Keep and Discard after the last fix, the sidebar Copilot's notes,
  dark mode, SQL Server.

- **Done in the final review, fix round 1.** **From T31 (review), needs a server change:** an owner's save of the open chat reads the
  archive state, then writes it. An archive or restore landing between the two is undone. Fix: make
  `isArchived` optional on `PUT conversations/{id}`, or check the version.
- **From T31, follow-ups (not scheduled):** Archived is filtered from the latest 200 chats, so older ones can
  be missing (add to T28's 200-row follow-up). To decide whether Leave applies, the client pages through
  Shared with me and the chat list; a server flag would be cheaper. A project whose chats are all pinned or
  archived says "No conversations yet" in the sidebar. A Viewer's row menu or chat logs 404s on the by-id and
  messages reads. The owner's second tab only shows a "Just me" archive after its next save (no hub event).
  A project collaborator with a direct share is still not offered Leave.
- **From T31's smoke, for T24:** the Memory section leaves a member's context panel once the chat is archived
  for everyone. Check that is wanted.
- **From T31, not checked live:** SQL Server, dark mode, a hub reconnect, a list reorder from a colleague's
  post, and either choice sent by a project owner standing in (the dialog was shown, then cancelled).
- **From T36 (review), needs its own task:** a chat with more than 500 stored rows shows only its oldest 500
  after a load or reload (`conversation.server.data-source.ts`), so recent messages drop off screen. Older
  than T36. Past 500 rows T36 keeps a live approval card it can't check; answering a dead one clears it.
- **From T36, needs confirming:** when a provider repeats tool call ids, a message typed after seeing the
  request doesn't cancel it. It waits until the request is answered, or you delete the message (SPEC R7).
- **From T36's smoke (existing behaviour, for the PR):** reloading the tab drops your held message after the
  60 s grace (R8), and until then it shows as anyone's, with no edit or delete. A second tab shows it under
  your name, not "You". The approval card survives the reload.
- **Looked into in the final review, fix round 1 (see below).** **From T36's smoke:** approving after another person's turn gave a reply that repeated
  their headline and said it shouldn't have run the tool (their message said "no tools"; T33 area). After a
  cancel the "Cancelled" tool chip showed twice. Unknown whether either is older than T36.
- **From T36, not checked live:** a project chat, a hub disconnect without a reload, dark mode, and a reply
  that asks for several approvals.
- **Done in T31.** **From T28's smoke, for T31 (bugs, project Viewers without a direct share):** starter prompts show under the
  read-only banner on an empty chat, and clicking one shows the message as sent, then an error. The context
  panel offers "Leave conversation", but Leave answers 404. The server refuses both.
- **From T28's smoke, for later smokes:** `t2.member@example.com` is in Administrators, so no two-user smoke
  so far covers a user with fewer CMS permissions.
- **From T21, for T24:** the project share picker has no memory warning, and the Memory tab isn't re-read on a
  role change.
- **From T28, needs a change on the server:** a project Viewer's open chat doesn't show in the sidebar when it
  isn't among the loaded rows (R23): the shared view has no `projectId`, and Viewers get 404 on the by-id read. It did not
  reproduce in the two-user smoke with 61 chats, so it may need more than 200.
- **Done in T31.** **From T28, for T31:** the row menus still offer Pin to owners only; the calls now use the `pin` endpoints.
- **From T28, follow-ups (not scheduled):** a colleague's post sends no list event, so the new order shows at
  the next list read. Other people's project chats use up the 200-row list, so older pins and loose chats can
  drop out of Pinned and Recent (needs a server query). A pinned project chat pushed past 200 while the list is
  held can show in Pinned and its project until release. The Chats tab re-reads all pages up to the current one
  on every refresh. Its "Show" menu stays open after a choice. Not checked live: hub reconnect, Retry
  after a failed load, live updates for a Viewer, more than 200 chats, dark mode.
- **From T21, for T28:** a project chat that is also shared directly with you shows under the project and
  under "Shared with me".
- **From T21, needs a decision:** a member's chat rows inside a shared project carry no shared sign (only the
  project row does). In a project chat, the person who started it sees "Not shared with anyone yet." and
  Choose, though project members can read it (wording done in T28). A non-super owner can't pick the super admin in the hand-over
  picker (CMS hides that user), so Leave is stuck if they are the only collaborator; Make owner works.
- **From T21, follow-ups (not scheduled):** a failed access read after a save or members change hides Save
  until the next change or reload. A removed Viewer with a project chat open isn't told. A newly added Viewer
  sees the share only after reload (R16). A Viewer's "Shared with" box shows only the owner. No test for an
  older project re-read answering late, or a save during a re-read. Lists load twice on first entry. A list
  read just as the token expires could refresh an idle user's token (about a second). A tab that leaves the
  Workspace keeps its socket until the token expires. The deleter's other tabs see "You no longer have
  access". The dark-theme shared sign on a selected project row is faint. Not checked: hub disconnect and
  reconnect, a Viewer's composer, removal while in a project chat, SQL Server.
- **From T20, for T21:** a member can still type in the project editor's name, description and instructions;
  Save ignores them and reports success. The open project editor isn't re-read live (no hub there), so a
  member sees the owner's new attachment only after reload (their Save keeps it).
- **From T20, for release:** the Workspace's minimum `Umbraco.AI` must include the new `itemDetail`,
  `canRemove` and `canChange` properties (older Core shows every remove button, the server still refuses), and
  its minimum `Umbraco.AI.Agent.UI` must include `returnedDraft$` (older loses a refused first message).
- **From T20, follow-ups (not scheduled):** a second chat attachment edit queued behind a refused one is
  dropped too. A member editing a resource they just added, while that save runs, loses the edit (new id).
  A Viewer on a directly shared chat sees no "Added by" (`shared-view` returns no attributions). Not checked
  live: a refusal from real content or media permissions, a Viewer, editing a resource, sending again after
  a refused new chat, dark mode, SQL Server.
- **From T19, for T21:** project share, remove and stop sharing must send the project's UPDATED event, as the
  chat calls do, so Leave and Delete menus refresh. The sidebar doesn't reload projects on a project `members`
  change. A member can't see a shared project in the sidebar, so their Leave is only in the project's header menu
  (by URL). A project handed over with Stay drops out of the old owner's sidebar until shared projects are listed.
  Members still see Save and editable fields in the project editor, and the open editor isn't re-read after a
  hand-over with Stay. Live update of the new owner's screen after a project hand-over wasn't checked.
- **From T19, follow-ups (not scheduled):** the hub only connects while a chat is watched or a message queued,
  so on other screens a menu or another tab can stay stale until reload (Leave then shows a plain warning). A
  project Viewer with a direct share on a project chat is offered Leave with wording that says they lose the
  chat, though they can still read it. Project Delete and New chat are hidden if the access read fails. The
  launcher's Recent list doesn't refresh after leaving from the sidebar. A scrolled sidebar's share badge paints
  over the "New chat" button. Not checked: cancel on the leave dialogs and picker, a real touch device, dark mode,
  narrow widths.
- **From T18, for T19:** the owner row shows to everyone but the starter. `access` and `isStandingIn` drive the
  panel's controls; row buttons are `uai:share` entity actions (`share/`).
- **From T18, for T21:** reuse the picker with `viewerUpdates: false` and `uai-share-list` with a project
  `UaiShareTarget`. A new direct share doesn't appear in the member's open sidebar until reload, so the sidebar
  work should cover it.
- **From T18, follow-ups (not scheduled):** a Viewer made a Collaborator stays read-only until reload (Viewers
  get no hub events, per R16). Lowering to Viewer logs three 404s in the member's console. A third-party row
  action's `getHref` uses `pushState` (no open in new tab, external links fail) and no `UmbActionExecutedEvent`
  is sent. In the picker, a Role set before choosing the person is replaced by their current one.
- **From T16, for T17 (wiring the library):** supply `queue$` (a list, even empty, keeps the composer open
  during runs; the context's `sendUserMessage` must then queue), pass the queue id as `messageId` on `yourTurn`,
  `editQueuedMessage`/`deleteQueuedMessage` (edit returns the draft, or undefined once the turn started),
  `typingNames$` (expire without flicker), `userTyping` (throttle to once a second), `observedReply$`,
  `respondToApprovals`, `sender` and `toolApprovals` on messages, and `onRunRefused` (return true on 409 and keep
  the message; `message` is undefined for approval answers, tool results and redo).
- **From T16, for T17 (order):** `Watch`, load, then `observeRun` (loading ends an observation; add `gap()` when
  opened mid-run). On `runFinished` call `end({ failed })` then `reloadMessages()`; reload on `runStarted`, a gap,
  reconnect, 403 and 409 too. In the Workspace mapper use `aguiMessageId` as a user message's id, map a Waiting
  call to pending (not error or "Result unavailable"), and keep hidden tool rows. `loadInitial` returns `[]` on a
  failed request, so make it throw or a reload blanks the chat.
- **From T35, for T17 (approvals):** `toolApprovals` now returns `title`, `message` and `confirmPhrase` for your
  own waiting calls, so `respondToApprovals` can be supplied. A waiting approval of yours with `title` null must
  not be approvable (deny only, or ask to send again): a tool that wanted a typed phrase must not become
  approvable without one. They are worked out on each read, so a name in them can differ from the live card.
- **From T35, for release:** the Workspace needs this `Umbraco.AI.Agent`, and that needs this `Umbraco.AI` (both
  use new internals), so release all three and raise both floors.
- **From T16, to confirm:** in the dark theme other people's messages look the same as your own, because that
  theme gives `--uui-color-current` and `--uui-color-selected` the same blue. Only the name tells them apart.
- **From T15, for T28:** the chat list now includes other people's chats in shared projects. The sidebar's pin
  still uses the owner-only update, so it answers 404 for them (use the `pin` endpoints), and they count toward the
  200-row list. Shared with me now sends `includeArchived: true`, so it also lists chats the recipient archived
  for themselves.
- **Done in T31** (the T31 part). **From T15, for T17 and T31:** the open chat saves its whole in-memory copy, so a change made elsewhere (archive,
  resources) can be undone by the next agent or context edit until the chat refetches.
- **From T15, for release:** sidebar pin, rename, move and archive removed a chat's direct resources, because the
  list returns none and the row was written back. The bug is in released v18 (v17 and v19 not checked). Fixed on
  this branch.
- **From T34 (review, not scheduled):** two overlapping saves by the starter can announce the wrong move, because
  `Moved` is worked out from a copy read before the write. A tab can then stay stale until reload, with up to 1
  second of cached access. Fix: have the repository report the project it replaced.
- **Done in T31.** **From T34, for T15 and T31:** `PUT conversations/{id}` without `isArchived` restores an archived chat, so a
  client must always send it when it moves a chat.
- **From T34, not checked live:** SQL Server, several tabs or reconnects, a project owner standing in, a queued
  message surviving a move with a direct share, Snapshot shares and delete events.
- **From T14, for T16 and T17:** `accessRemoved` with only a `projectId` doesn't mean every chat in the project is
  gone (a direct share can keep one), so refetch. A member moved to Viewer gets one `members` change. An agent
  change sends no event. `conversationAdded` is sent when the chat is created, just before its first message is
  saved.
- **From T34, for T16 and T17:** `conversationChanged` can also be `archive` or `project`, and `projectChanged`
  can also be `title` or `attachments`. On `project` the chat's project changed, so reload the lists of both.
  `conversationAdded` can name a chat the tab already has (moved between projects, or a viewer made a
  collaborator by the move), so add or replace by id.
- **From T34, not scheduled:** a failed audience read is logged and not retried; if it fails before a move,
  nobody gets `accessRemoved` for it (queued messages still go). Viewers who keep a moved chat get no event. A
  project's description change sends no event.
- **From T12, for T16 and T17:** a watcher gets no sender message, reasoning, state, step or messages
  snapshot events, so refetch on `runStarted` and `runFinished`. Drop the streamed reply on any `RUN_ERROR`
  (watchers get a generic error, never the guardrail code). `runFinished.failed` is true for a stopped or
  disconnected run too. A run paused for approval ends as `success`, after one custom `approval_waiting`
  event (`toolCallId`, `userKey`, `userName`) per approval; it is live only, so a chat opened later needs the
  same from the saved messages (T33 and T16). After an approval resume a watcher sees the tool result as
  private until it refetches. `runId` on the hub is the server's own.
- **From T12, for T13:** send `queueChanged` and `yourTurn` through `CopilotWorkspaceHubBroadcaster`'s
  per-connection queue, marked to keep where a drop would matter.
- **From T12 (review, not scheduled):** a kept message is dropped with no log line when access still can't
  be decided after the last try (`CopilotWorkspaceHubBroadcaster.cs`).
- **From T12, for the PR:** the hub refuses an `Origin` that is neither the request's host nor
  `Umbraco:CMS:Security:BackOfficeHost`; a proxy that rewrites the host needs forwarded headers or that
  setting. Watchers see ordinary tools' arguments and results, as in the saved chat.
- **From T11, for T12, T13 and T17:** a connection closes when its access token expires (300 s on the demo
  site), so `seq` gaps and reconnects are routine.
- **From T11, for T13:** `Watch` returns a plain `Task`; make it return `WatchState`. Gate `Queue` again.
  Queued items must keep their place across these reconnects (grace period or original `dateQueued`), which
  ARCHITECTURE doesn't cover. `Queue` content over SignalR's 32 KB message limit fails.
- **From T11, for T14:** the connection map has no "all connections of a user" method yet. Don't gate
  `accessRemoved` on `GetChatMemberAsync`: the people it goes to fail it.
- **From T11, for T17:** expiry and sign-out both close the socket. In the smoke, expiry let automatic
  reconnect start but every retry failed with the old cookie; sign-out was seen (builder) to close without
  `allowReconnect`, so restart in `onclose` too. Reconnecting must not refresh the token for an idle user, or
  the backoffice's idle timeout is defeated. A connection refused by the 30-per-user cap or the user check is
  aborted with no reason, so don't retry in a tight loop. Send `Typing` at most once a second and `Watch` again
  after every reconnect. Refusal messages end "You don't have access to this chat." Honour skip-negotiation.
- **From T11, not scheduled:** SignalR logs every refused call as `[ERR]` with a stack trace. Single server
  only: no backplane.
- **Done in T31.** **From T30, for T31 (and release):** call `shared-with-me?includeArchived=true`. Until T31, a
  chat its owner archives vanishes from a recipient's "Shared with me", and only the owner can pin
  in today's client. Don't release T30 without T31.
- **From T30, a follow-up (older than T30):** on SQL Server the chat list scans the chat table
  when no chat is in any project (`DbContextMembershipExtensions.cs:109`; adding
  `ProjectId != null` to that id set is untested).
- **From T30, local databases:** the Collaboration migration was amended in place again, so a
  database that had already run it needs the `UserState` table added by hand (done on the demo
  site, 23-12-2026).
- **From T30, small:** the first old-style `PUT` on an upgraded chat with contexts still bumps the
  version once, because the contexts column is rewritten from its old format.
- **From T1, for the PR:** undoing the migration on SQL Server cuts context lists longer than 4000 characters.
- **From T3 and T4:** code that needs both rows locks the conversation, then the project
  (T5 did the project side). The run lock (T7) only touches the conversation row.
- **From T3, for T16 and T19:** a member's save must send other people's resources back unchanged (position aside), and a new resource a member adds comes back with a new id, so reload from the response.
- **From T3 and T7:** CI never runs `SqlServerAttachmentLockTests` or
  `SqlServerOwnershipLockTests` or `SqlServerRunLockTests` (opt-in, projects included). Set `UMBRACO_AI_TEST_SQLSERVER` and run them by hand when
  these repositories change.
- **From T4, for T13 and T14:** changing a Collaborator to Viewer publishes no notification, so
  decide how their queued messages and hub features are dropped.
- **From T4, for T22:** Collaborative shares send today's email, which says the recipient can't
  send messages.
- **From T26, for T13 and T14:** leaving or being removed from a project also moves the owner's
  controls on that person's chats to the project's owner, and being added back moves them back.
  Nothing is published for it beyond the project's members-changed notification.
- **From T5, for T14:** project shares are gone by `AIProjectDeletedNotification`, so collect
  members before the delete. Changing Collaborator to Viewer publishes nothing. The project and
  conversation saved and deleted notifications are published with the request's token, so a
  client disconnect can skip handlers (older code); publish them as the share notifications are.
- **From T25, for T20:** the refusal message doesn't name the refused item. The client's `#write`
  (`conversation-workspace.context.ts`) updates the screen first and doesn't roll back, so after a
  403 every later save resends the item and fails too: roll back as well as showing the message.
- **From T25, hardening (not scheduled):** allow a blank `contentId` only when every key of that
  name is blank (today a mixed-case duplicate is stopped by the parser throwing); cover the
  "saved back untouched" round trip through the real repository; another package's resource type
  can now make an owner's save answer 500 or 403 if it fails to resolve.
- **From T25, for the PR:** existing single-user behaviour changes. A context holding any page or
  media the person can't read can no longer be attached by them (before, the run left that part
  out), and someone without the Content section can't attach a context that holds a page.
- **From T8, for T15 and T18:** the current client lists a Viewer's chats but can't open them;
  they open through `shared-view`.
- **From T8, for T22:** the invite email wasn't verified live: the demo site's mail pickup folder `umbraco/Data/TEMP/Emails` doesn't exist, so sends fail with `DirectoryNotFoundException`.
- **From T9, small:** `PUT /projects/{id}` still answers 404 when a handler cancels the save;
  `AIProjectSaveCancelledException` can now answer 400.
- **From T23, for T24:** `conversation-context-panel.element.ts` shows memory actions only for a
  chat that isn't shared to you, and fetches project memory for the owner only.
- **From T23 (not scheduled):** `UserHasActiveLiveShareAsync` has no production caller now; it is
  public and has shipped, so it stays unless someone obsoletes it.
- **From T27, for T28:** regenerate the client (T15). `orderBy` values appear as `LastActivity`,
  `Name`, `Created`; the operation is still `getAll`. A chat's owner name is `startedByName` and
  its `hasActiveShares` counts shares of the chat only, not of its project.
- **From T27 (not scheduled):** the older `search` branch in `EFCoreAIConversationRepository` uses
  `ToLower()`, which follows the request culture (a Turkish user's capital I can miss on SQL
  Server), and doesn't fold non-English letters on SQLite.
- **From T27, for the PR:** on SQLite, name order folds A to Z only, so "Ærø" sorts after "Z".
  `ProjectChatsListTests` also has opt-in SQL Server runs CI never does.
- **From T29, for T12, T13 and T14:** a saved memory call or result shows by whose run it was, stamped as the run is
  stored (`AIRunSender`). Any new code that stores tool calls or results must stamp them too: once a second
  person has written in a chat, an unstamped memory call or failed result shows to nobody.
- **From T29, for T16:** a hidden memory result is flagged `private: true` (empty text, empty id). The memory
  notes don't read the flag yet, so show it as "something was remembered" with no actions.
- **From T29, for the PR:** the arguments of someone else's `remember` call are always blanked, even for a shared
  memory; its text still shows from the result, which is what the chat note reads. A save denied because another
  person wrote in the chat shows its original sender the "held for the owner" note.
- **From T29 (not scheduled):** reply and reasoning text can repeat "about you" text the model was given, and
  is not redacted. A shared-space memory later moved to "about you" keeps showing its old saved result.
- **From T29 (review, not scheduled):** `AIMemoryTextRedactor.IsMemoryResult` checks a result's shape
  before which tool was called. In a chat that mentions `remember` or `forget`, another tool returning
  `status` plus `memory.text` with no space or id shows as a held memory, to a private chat's owner too.
  Fix: skip results whose id belongs only to other tools' calls.
- **From T29 (review, not scheduled):** with repeated call ids in a shared chat, another tool's unstamped
  result that quotes someone's whole memory note is hidden from everyone, whoever ran it included.
- **From T29, for the PR and release:** the Workspace now implements `IAIFileThreadAccessProvider`, new in
  `Umbraco.AI.Agent`, so release both and raise the Workspace's `Umbraco.AI.Agent` floor.
- **Found in T29, deserves its own issue (not T29's):** an approval-required tool called with no arguments
  breaks every later turn of that chat ("no matching ToolApprovalResponseContent"), private chats included.
  The agent's approval binder repairs calls that have arguments. Predates T29.
- **From T29, for the PR:** `AIFileStore.StoreAsync` now throws for a thread id with a slash, a trailing dot or
  space, `:$`, or `~` plus a digit, and for `.` or `..`. It accepted them before; built-in clients use GUIDs.
- **From T10, for T16:** streamed reply ids aren't saved. The client keeps the message ids it added for
  each run and, on refetch, replaces that whole streamed tail with the fetched rows. Never match assistant
  or tool messages by id; match user messages by `aguiMessageId`.
- **From T10, for T17:** `stream-agui` and `after-last-user` now answer 409 while a reply runs, and 403 for
  an approval that isn't the sender's or is no longer open. The client handles neither yet. Stop followed
  at once by a resend can get 409 for a moment. Regenerate the client (T15) for the new status codes.
- **From T10, for T33:** another person's message auto-denies your pending approval, and the model is
  told the browser was reloaded. The user chose to keep the request open instead (R27).
- **From T10 (not scheduled):** `AIResentTurnMerger`'s resent-turn merge can no longer match in the
  Workspace, so it and its tests can go. A tool-call `resume` entry for a call with no id and no stored
  result keeps its `generated-` id (not our client's path). `AGUIMessageConverter`'s empty-id change has no
  test in `Umbraco.AI.Agent`. Memory's outside-content guard doesn't count other members' earlier chat
  text, and a new project owner inherits trust in text the old owner wrote.
- **From T32, for T16 and T17:** resending a stopped message (same id) answers 400 once part of a reply was
  kept; redo or a new message works. After a run that kept only the user message, the resend runs. A send
  right after a disconnect can get one 409.
- **From T32, for the PR:** a stopped or failed run now keeps the user message, the streamed text and
  finished tool results; before it kept nothing, the user message included. It keeps nothing when a
  guardrail blocked the run or the run failed before reaching the model pipeline. With output guardrails a
  cut-short reply loses its text; with input guardrails nothing is kept before the model has answered. An
  unfinished call is stored as "Aborted" even if it may have acted.
- **From T32 (not scheduled):** `AICutShortRun` tracks answered calls by call id only, so a provider that
  repeats ids or sends none could leave a later unfinished call without a result (read, not tested). The
  no-argument approval bug noted under T29 is still there for runs that finish normally.
- **Found in T10, deserves its own issue (read in code, not reproduced):** the chat client's
  `#mergeMessagesSnapshot` replaces its list with `MESSAGES_SNAPSHOT`, but a saved chat sends only new
  messages, so attaching a file in a chat with history would clear earlier messages until reload.
  A frontend tool called in that turn then sends nothing back and the run answers 400. Fix before release
  (T16 or T17).
- **From T10, for release:** the Workspace needs this `Umbraco.AI.Agent` (the converter change).
- **For T33 (test done 23-12-2026: keeping the request open works, on fake and real Anthropic runs):**
  1. `ConversationChatHistoryProvider.ProvideChatHistoryAsync`: for the model only, turn each unanswered
     request into its call plus a "still waiting for <name>" result. Never store it.
  2. `GetDanglingApprovalRequestsAsync`: return only the sender's own requests.
  3. `AGUIStreamingService.StreamCoreAsync`: put a cancelled request's denial before the new message, with
     honest wording. In private chats too: today the model ignored the new message and asked again.
  4. The model asked for the same action again in the colleague's run. When approving, if the same tool and
     arguments already ran since the request, don't run it again; answer with that reason. Check it under
     the run lock.
  5. With thinking on, approving late once gave an empty reply; dropping the thought or moving that turn last fixed it.
  6. Still to test: a guardrail-blocked run after the tool ran (the request could stay open and run again),
     redo, stopped runs, lost access, memory redaction, several calls in one reply, a real database.
- **From T33, for T13, T16 and T17:** the messages read carries `toolApprovals` per message (`toolCallId`,
  `status`, `cancelReason`, `userKey`, `userName`): Waiting, Approved, Denied, Cancelled (NotAnswered,
  SameAction, AccessChanged) or Unconfirmed (approved or started, outcome not saved). Snapshot viewers get
  none. Show buttons only when `userKey` is the signed-in user. Open chats aren't told live that a request
  was cancelled, so refetch. Answering a closed or someone else's request answers 403. The TypeScript client
  isn't regenerated yet (T15).
- **From T33, for the PR:** a new message now cancels your waiting request in private chats too, ahead of
  the message, even if a guardrail then blocks that message. A vague "ok, go ahead" from another person
  can raise their own request for the same action; nothing runs until they approve it.
- **From T13, for T17:** hold the item before calling `Queue` (`yourTurn` can arrive before the call returns). Drop it
  once its send starts and don't `Queue` that id again. `Unqueue` a `yourTurn` for an id no longer held, and ignore a
  repeated one. A 409 keeps the item queued. After every reconnect, `Queue` again with the same ids within 60 s to keep
  the place. A hub message received while `Watch` is pending wins over its result. `queueChanged` only reaches tabs
  watching that chat. The limit message arrives after SignalR's "An unexpected error occurred ... HubException:" prefix.
- **From T13, for T14:** a removed member's queued message stays visible to others until the next queue change, turn
  or `Watch`. Drop it from the members-changed handler.
- **From T13, not checked live:** removal after 3 missed turns, the 50 per chat and 50 per person limits, the 409
  retry and a server restart (unit tests only, except the restart itself).
- **From T17, for T18 and T20:** a member's context and resource edits in the side panel still use the
  owner-only `PUT` and fail; T20 must use `PUT …/attachments`. A member also sees the "Choose" button that
  should be the owner's (T18). The share picker doesn't offer Collaborative yet, so the T17 smoke shared
  through the API.
- **From T17, for T21:** `accessRemoved` with only a `projectId` doesn't reload "Shared with me".
- **From T17, needs a decision:** a removed Viewer with the chat open isn't told (Viewers don't connect,
  though R16 says they get `accessRemoved`). A member who leaves a chat untouched past token expiry gets no
  live updates until they move the pointer, focus the window or return to the tab. A message queued during
  your own run cancels your approval card before you can answer it. A stopped request can be answered on the
  next person's turn, under their identity. While the model is still thinking, watchers don't yet see the
  question (it is relayed with the first output, so a guardrail-blocked message is never shown).
- **From T17, follow-ups (not scheduled):** send the expected last user message id with the truncate call and
  answer 409 if it differs (today a colleague's whole send and reply landing between the client's read and
  its delete would be removed). Stored images show to others, and on reopen, as a file chip only. The live
  `userMessage` text has no length cap. Add a test that a redacted message reaches members redacted. Ignore a
  `pointermove` that didn't move. Private chats get their own events echoed back. A failed message kept in the
  thread could cross chats if the chat context were reused (not reachable today). The model sometimes says it
  had not called a tool that it had, after an approval that others posted around.
- **From T17, older than this branch:** a `stream-agui` call that can't connect retries forever with no error
  (`serverSentEvents.gen.ts` has no retry limit unless one is set), in private chats too. From code reading
  only: regenerate after a send that never reached the server removes the previous answer on released lines;
  check v17 and v19.

## Tasks

- **Baseline** (22-12-2026, after merging `v18/dev`): Workspace solution builds with 0 errors; 269 unit tests (3 skipped) and 11 integration tests pass; all frontends build.
- **T1** `70e0c46f2` Workspace solution build 0 errors; unit 285 passed, 3 skipped; integration 18 passed; format and pre-review checks clean; review PASS in 1 round; demo site smoke PASS through the Management API on SQLite (migration applied, old-form chat contexts read and saved, new project and chat with contexts saved and re-read; old-form project row not checked live, covered by integration test only; UI not driven). SQL Server: migration generated; its SQL scripts were applied up and down on a throwaway SQL Server 2022 container by the reviewer, but no site or repository run on SQL Server.
- **T2** `33f450b12` Workspace solution build 0 errors; unit 340 passed, 3 skipped; integration 32 passed; format and pre-review checks clean; review PASS in 2 rounds (round 1: format only); demo site smoke PASS through the Management API on SQLite (member reads messages of a Collaborative share, 404 before sharing, on a Live share and after revoke; writes and GET by id refused; project owner lists and reads a member's chat). Not run: shared-project access live (no sharing endpoint until a later task), a non-admin member, SQL Server, UI.
- **T3** `0665ce920` Workspace solution build 0 errors; unit 415 passed, 3 skipped; integration 36 passed, 8 skipped (the opt-in SQL Server lock tests, which passed 8/8 on a throwaway SQL Server 2022 container, run by builder and reviewer); format clean; pre-review checks: one test-skip finding kept and accepted by the reviewer; review PASS in 2 rounds (round 1: SQL Server race, unreadable settings); demo site smoke PASS through the Management API on SQLite (attribution stored and not forgeable, old rows re-save, projectId rule on create and update, non-owner PUT 404). Not exercised live: the member attachment methods and the access guard (no route until T8/T9), a Collaborator on a shared project, the UI.
- **T4** `3e5955939` Workspace solution build 0 errors; unit 444 passed, 3 skipped; integration 61 passed, 22 skipped (opt-in SQL Server lock tests, which passed 22/22 on a throwaway SQL Server 2022 container, run by builder and reviewer; no persistence change after that run); format: only pre-existing using-block blank lines in untouched lines; pre-review checks: one test-skip finding kept and accepted by the reviewer; review PASS in 2 rounds (round 1: post-commit notification lost on client disconnect); demo site smoke PASS through the Management API on SQLite (Collaborative share, member reads, role change in place, unknown user 400, non-owner 404, revoke, re-share, owner PUT and delete). Not exercised live: leave, stop sharing and hand over (no endpoint until T8), message content and a successful Snapshot share (chat had no messages), SQL Server, UI.
- **T5** `2d7243179` Workspace solution build 0 errors; unit 482 passed, 3 skipped; integration 91 passed, 50 skipped (opt-in SQL Server lock tests); reviewer ran all 141 with none skipped on a throwaway SQL Server 2022 container, read-committed snapshot on and off; format: only pre-existing using-block blank lines in untouched lines; pre-review checks clean; review PASS in 1 round; demo site smoke PASS through the Management API on SQLite (project create, read, list, update, attachments, delete; chats inside a project; delete refused with own chat; non-member 400/404). Not exercised live: the project share service, a shared project and the other-members'-chats delete refusal (no route until T9), SQL Server, UI.
- **T25** `fec9d02b3` Workspace solution build 0 errors; unit 542 passed, 3 skipped; integration 91 passed, 50 skipped (opt-in SQL Server lock tests, not run; no persistence change); format and pre-review checks clean; review PASS in 1 round; demo site smoke PASS through the Management API on SQLite (member owner: 403 on create, update and repoint with unreadable content and contexts, saved with readable; older chat and project re-saved after access was narrowed; admin content and media create; deleted and recycled pages still accepted for a root start node, not tried with a limited one). Not exercised: attachment-save routes (none until T8/T9), UI, SQL Server.
- **T6** `fd704cb7d` Both solutions build with 0 errors; Workspace unit 573 passed, 3 skipped; integration 93 passed, 56 skipped (opt-in SQL Server); all 149 integration tests passed on a throwaway SQL Server container after the persistence change (none since); Agent unit 966, integration 109 passed; format and pre-review checks clean; review PASS in 3 rounds (rounds 1 and 2: a resent message could be credited to a colleague by swapping its attachment); demo site smoke PASS through stream-agui with Anthropic on SQLite (reply finished, sender stored on user rows only, snapshot carried the real name over a forged one). Not exercised live: two different users in one chat, SQL Server, UI.
- **T7** `9984c06af` Workspace solution build 0 errors; unit 573 passed, 3 skipped; integration 107 passed, 60 skipped (opt-in SQL Server); all 167 passed with none skipped on a throwaway SQL Server 2022 container (builder, including concurrent takes); no pending model changes on either provider; format clean; one pre-review finding kept (opt-in Assert.Ignore, judged fine); review PASS in 1 round; demo site smoke PASS on SQLite (new chat, one Anthropic turn, rename, re-read). The lock has no caller until T10, so it was not exercised live; the amended migration was not applied to a fresh demo database (the column was added by hand to the existing one).
- **T26** `d50584903` Workspace solution build 0 errors; unit 619 passed, 3 skipped; integration 201 passed with none skipped, on a throwaway SQL Server 2022 container (removed after); format and pre-review checks clean; review PASS in 2 rounds (round 1: the chat list query scanned every chat on SQL Server); demo site smoke PASS through the Management API on SQLite (chats with no project and in the caller's own project: create, list, search, open, rename, pin, archive, one Anthropic turn, truncate, move in and out, delete; project delete refused while a chat was in it). Not exercised live: a departed starter or the project's owner standing in (no project sharing endpoint until T9), a second user, chat sharing, attachments, SQL Server, UI.
- **T8** `2a2e3cffd` Workspace solution build 0 errors; unit 687 passed, 3 skipped; integration 202 passed with none skipped on a throwaway SQL Server container (after that only using order and one unit test changed); pre-review checks clean; review PASS in 2 rounds (round 1: snapshot with no cutoff, reply ids, owner-only fields); demo site smoke PASS through the Management API on SQLite with two users (share, member read, attach, refused remove, leave, hand over, stop sharing, Viewer live and snapshot; member user put back and disabled). Not exercised live: anything through a project share (no endpoint until T9), sending as a member (T10), member resource attachments, truncate as a Collaborator, the invite email, SQL Server, UI.
- **T9** `8b258391a` Workspace solution build 0 errors; unit 734 passed, 3 skipped; integration 203 passed with none skipped on a throwaway SQL Server 2022 container (removed after), and 125 passed, 78 skipped after the fix round (no repository change); format and pre-review checks clean; review PASS in 2 rounds (round 1: members could not read a project's shares); demo site smoke PASS through the Management API on SQLite with two users (share, member reads and starts a chat, attachments, leave, stand-in, re-add, delete refused, Viewer, hand over, stop sharing; member user put back and disabled, its demo password changed). Not exercised live: sending as a member (T10), owner removing one share, hand over with leave, content and media resources, invite email, SQL Server, UI.
- **T23** `c513f4dc8` Workspace build 0 errors; unit 772 passed, 3 skipped; integration 125 passed, 78 skipped without SQL Server (no repository changed, opt-in tests not run); review PASS in 1 round; live two-user Management API smoke on SQLite PASS for Collaborator, Live Viewer, Snapshot Viewer, removed user and chat-only member on a chat and a project, plus held text hidden from the Live Viewer. A member's own chat turn is not exercised until T10.
- **T27** `b9d81a8b7` Workspace build 0 errors; unit 808 passed, 3 skipped; integration 278 passed, none skipped, on a throwaway SQL Server container (removed after); review PASS in 2 rounds (round 1: name filter followed the request culture); pre-review check: one kept finding (opt-in SQL Server Assert.Ignore); two-user Management API smoke on the SQLite demo site PASS (715 checks: filters, orders, paging, stranger empty page, Collaborator share list, owner-only hasActiveShares, today's call). Not exercised: UI, live SQL Server site.
- **T29** `7cb5f3270` Workspace and Agent solutions build with 0 errors; Workspace unit 910 passed, 3 skipped; integration 281 passed with SQL Server on a throwaway container after the last repository change, 164 passed and 117 skipped without it on the final code; Agent unit 983, integration 109 passed; format and pre-review checks clean (after that only a whitespace format fix in one test file); security review PASS after a rethink (3 FAILs in 5 rounds); two-user Management API smoke with real Anthropic turns on the SQLite demo site PASS, 58 checks (memory text hidden from member and new owner, own kept, file opens, 404 after removal). Not exercised: a member's own turn (T10), a new owner's turn, project sharing, held memories and forget live, UI
- **T10** `337e06118` Workspace and Agent solutions build with 0 errors; Workspace unit 980 passed, 3 skipped; integration 293 passed, none skipped, with SQL Server on a throwaway container (removed after); Agent unit 983, integration 109 passed; format and pre-review checks clean; security review PASS in 5 rounds (rounds 1 and 4 failed); two-user Management API smoke with real Anthropic turns on the SQLite demo site PASS after one FAIL (collaborator and owner turns, 409 on a second send, disconnect frees the lock, Viewer and removed person 404, shared project, hand-over, truncate by role, forged request messages ignored, frontend tool and approval round trips, redo asks for approval again). Not exercised: UI, the 90 second stale lock, a never-shared user, a SQL Server site
- **T32** `952c764fc` Workspace solution build 0 errors; unit 1023 passed, 3 skipped; integration 174 passed, 119 skipped without SQL Server (293 passed, none skipped, on a throwaway SQL Server 2022 container before the fix round; no persistence change); Umbraco.AI.Agent not touched; format and pre-review checks clean; review PASS in 2 rounds (round 1: a finished call stored as Aborted when another call in the batch was cut short); demo site smoke PASS through the Management API with real Anthropic turns on SQLite (stop mid-text, after a tool result, at tool start and with two calls; failed run; two users; resend and redo; approved tool with arguments). Not exercised live: failure after output had streamed, guardrails, frontend tools, the no-argument approval, a SQL Server site, UI
- **T30** `8a1924b9d` Workspace solution build 0 errors; unit 1077 passed, 3 skipped; integration 319 passed, none skipped, with SQL Server on a throwaway container (only usings and comments changed after; then 187 passed, 132 skipped without it); fresh install, upgrade from the released schema and Down on both providers; format clean; one pre-review finding kept (opt-in SQL Server Assert.Ignore); review PASS in 2 rounds (round 1: import order); two-user Management API smoke on the SQLite demo site PASS (8 areas: separate pins, both archives, Viewer, removed and re-added, hand-over, project list, old PUT). Demo database: table added and pin copied by hand. Not exercised: UI, the version number and migration live, a SQL Server site, hand-over with leave
- **T11** `db1dbb0aa` Workspace solution build 0 errors; unit 1142 passed, 3 skipped; integration 187 passed, 132 skipped (opt-in SQL Server; no persistence change); hosting tests use a small TestServer with a fake token; format and pre-review checks clean; review PASS in 1 round; demo site smoke PASS with a real SignalR client and two users on SQLite (anonymous 401; owner and Collaborator typing over two tabs; Live, Snapshot, stranger refused; removed, downgraded, disabled, section removed receive nothing; sign-out and 300 s token expiry close the socket; CMS server event hub still connects). Not exercised: SQL Server, multi-server, the connection cap live, a browser client
- **T12** `e0c3b0a17` Workspace and Agent solutions build with 0 errors; Workspace unit 1231 passed, 3 skipped; integration 187 passed, 132 skipped (opt-in SQL Server; no repository change), 4 full runs green after one unnamed integration failure in the builder's first run; Agent unit 985, integration 109 passed; format and pre-review checks clean; security review PASS in 2 rounds; demo site smoke PASS with a real SignalR client, two users and real Anthropic turns on SQLite (order over two tabs both ways, about-you memory hidden, approval pause, stop, share revoked mid-reply with nothing after, Live and Snapshot refused, stalled watchers not slowing the sender, foreign Origin refused). Not exercised: SQL Server, multi-server, a browser client, guardrails
- **T33** `1d1c10ac1` Workspace solution build 0 errors; unit 1284 passed, 3 skipped; integration 372 passed, none skipped, with SQL Server on a throwaway container (removed after); Agent unit 986, integration 109 passed (Agent unchanged after that run); format and pre-review checks clean; security review PASS in 3 rounds (rounds 1 and 2 failed: stuck chat with thinking, SQL Server deadlocks, hand-over of old requests, user erase), then PASS on two small follow-ups; two-user Management API smoke with real Anthropic turns on the SQLite demo site PASS (member waits, owner chats, approve runs once, deny runs nothing, owner refused, own new message cancels, same action asked by both runs once, removed and re-added member refused, private chat approve and cancel); first smoke found the stand-in wording stopped another person asking for the same action, fixed and retested. Not exercised live: UI, watchers, SQL Server site, two approvals at once, several approvals in one reply, hand-over, redo, stopped or guardrail-blocked run
- **T13** `02f12d4ec` Workspace solution build 0 errors; unit 1366 passed, 3 skipped; integration 214 passed, 158 skipped (opt-in SQL Server tests, no persistence change); format and pre-review checks clean; review PASS in 2 rounds (round 1: queued message lost when the run lock was still held); demo site smoke PASS over the real hub and stream-agui with two users on SQLite and Anthropic (turn hand-off, Watch mid-run, Unqueue, reconnect keeps place, dropped connection removed at 60 s, order, Viewer refused and downgrade drops the item, length and per-person limits, unanswered turn moves on at 15 s). Not exercised live: removal after 3 misses, per-chat and 50-per-person limits, the 409 retry, server restart, browser UI, SQL Server.
- **T14** `3c76c881e` Workspace unit 1412 passed, 3 skipped; integration 376 passed with SQL Server (builder run); 2 review rounds, PASS; live smoke with two users over the hub and Management API passed, one Anthropic turn included
- **T34** `d48e4a018` Workspace unit 1444 passed, 3 skipped; integration 216 passed, 160 skipped (opt-in SQL Server, not run: no repository change); format and pre-review checks clean; security review PASS in 1 round; two-user smoke over the real hub and Management API on the SQLite demo site PASS (9 areas: moves in, out and between projects, direct share surviving, queued message dropped with one Anthropic turn, archive and restore, personal pin and archive silent, rename, attachments, Viewers)
- **T15** `bf0fc36a9` build:copilot-workspace passed; copilot-workspace vitest 160/160; opus review PASS in 1 round (regenerated client identical to a second generator run); browser smoke on the demo site PASS: list, private chat with reload, rename, archive/restore, project move, pin, resources kept after sidebar actions, snapshot share and stop, delete. Not covered: changes from a second tab or user, Live shares, SQL Server
- **T16** `24aa11747` build agent-ui, copilot, copilot-workspace; vitest agent-ui 157, copilot 53, copilot-workspace 160; prettier and pre-review checks clean; opus review PASS in 2 rounds (round 1: ignored types file not staged, restored approval card without title or confirm phrase, answered and refused approvals shown wrong); demo site smoke (SQLite): private chats in Copilot and the Workspace pass (send, stop, redo, approve, deny, attachment, tool chips, tables; Copilot's agent runs on OpenAI), attach fix pass, new parts through a throwaway harness in light and dark. Smoke failed one item, left open for the user: other-person pink is the same blue as your own in the dark theme. Not exercised: real hub events, live reply indicator, screen reader, restored card in a browser. Attach fix is its own commit 2ab5858c9. Screenshots: workspace-chat-after.png (Copilot section, New chat, Website Assistant), attach-history-after.png (same, attach a text file), copilot-chat-after.png (Content, Home, Copilot button), collab-chat-light.png, collab-chat-dark.png, collab-approvals-light.png, collab-approvals-dark.png (harness data)
- **T35** `8d214173b` Workspace unit 1465 passed, 3 skipped; integration 216 passed, 160 skipped (opt-in SQL Server, not run: no repository change); Agent unit 989, integration 109 passed; Core unit 3018 passed; build:copilot-workspace passed, copilot-workspace vitest 160/160; format and pre-review checks clean; opus security review PASS in 2 rounds (round 1: lookups unbounded after the time limit and across reads, stale IAITool doc comment, owner exclusion untested); two-user Management API smoke with real Anthropic turns on the SQLite demo site PASS (only the waiting person gets title and message, repeated reads run nothing, approve runs once, live interrupt unchanged). Not exercised: UI, SQL Server, a non-null confirm phrase live (no shipped tool returns one), a gone or throwing tool live, two approvals at once, a Viewer, deny
- **T17** `d2c2250f0` Workspace unit 1474 passed, 3 skipped; integration 216 passed, 160 skipped (opt-in SQL Server, not run: no repository change); copilot-workspace vitest 326, agent-ui 160, copilot 53; builds, format and pre-review checks pass; security review PASS after 3 failed rounds and a rethink, then PASS on the live-test fixes; two-user browser smoke on the demo site (SQLite, Anthropic) failed once, fixes re-checked PASS. Screenshots (Copilot, Shared with me or Recent, the chat): screenshots/shared-chat-before.png, collab-live-owner.png, collab-live-member.png, collab-live-typing.png, collab-queued.png, collab-queued-owner.png, collab-approval-waiting.png, collab-approval-waiting-owner.png, collab-live-two-users.gif. Not checked: shared projects, different permissions between members, MCP tools, a real network outage, SQL Server
- **T18** `d5c0fd4a0` copilot-workspace vitest 382 passed, build and tsc clean; Workspace unit 1494 passed, 3 skipped (integration and SQL Server not run: no server product code changed); prettier and pre-review checks pass; review PASS in 2 rounds (round 1: Make owner error text, stand-in Stop sharing text); two-user browser smoke on the demo site (SQLite) PASS: share as Collaborator, change role, Make owner and hand back, member view, Remove, Stop sharing, keyboard, project-chat Make owner message. Screenshots (Copilot, a chat, context panel Shared with): screenshots/share-picker-before.png, share-list-before.png, share-picker-after.png (Choose, pick a person), share-list-after.png, share-list-member.png (Shared with me), make-owner-confirm.png (crown), stop-sharing-confirm.png, share-live.gif (member's screen). Not checked: project sharing, attachment and memory warnings, dark theme, invite email, live queued or running replies
- **T19** `5fa1bff57` vitest 483/483 and copilot-workspace build pass; 4 review rounds (1 FAIL, PASS, 1 FAIL on the empty-menu fix, PASS). Two-user UI smoke PASS: member leave, owner hand-over with and without staying, Delete when no collaborators, project leave by URL, no Leave on project chats, then empty menu and keyboard re-check. Not checked: dialog/picker cancel, real touch device, live new-owner screen for a project hand-over, dark mode, narrow widths. Screenshots: screenshots/leave-owner-menu-{before,after}.png (Recent row menu), leave-member-menu-{before,after}.png (Shared with me row menu), leave-member-panel-{before,after}.png (chat, Context panel), leave-owner-dialog-after.png and leave-member-dialog-after.png (row menu, Leave)
- **T20** `57e92d7f9` core vitest 416, copilot-workspace 536, agent-ui 161, copilot 53; builds of all five frontends and prettier pass; Workspace attachment unit tests 166 passed (no C# changed); pre-review checks clean; review PASS in 2 rounds (round 1: a non-403 save failure dropped edits, a refused new chat lost the typed message, an edit during a save could drop another person's item); two-user browser smoke on the demo site (SQLite, no AI calls) PASS: add and remove as member, server 403 on removing another's item, Added by after reload, refusal message with rollback and working next save, live update of an open chat. Not checked: a real permission refusal, Viewer, editing a resource, dark mode, SQL Server. Screenshots (Copilot, Shared with me, the chat, Context panel; projects by URL, Details): context-panel-attachments-before.png, context-panel-attachments-after.png, attachment-refused-after.png, project-editor-attachments-before.png, project-editor-attachments-after.png
- **T21** `8e9d4dece` copilot-workspace vitest 594 passed, build, tsc and prettier pass (client only, no .NET change or run); review PASS in 1 round; two-user browser smoke on the demo site (SQLite, Anthropic) PASS on all 13 items: share with warning, shared project live in the member's sidebar, live chat both ways, new chats both ways, read-only editor with attachments saving, role change, Make owner and back, Remove, Stop sharing, member Leave, owner leave dialog, no hub connection outside the Workspace, narrow and dark layout. Not checked: hub disconnect and reconnect, a Viewer's composer, removal while in a project chat, SQL Server. Screenshots (Copilot, Projects, a project, Details): docs/plans/collaborative-conversations/screenshots/project-editor-sharing-before.png and -after.png, project-editor-member.png (as member), project-share-warning.png (Choose, pick a person), project-sidebar-before.png, -after.png and -member.png, project-leave-member-dialog.png (member, project menu, Leave), project-share-live.gif (member's sidebar)
- **T28** `f4b7c91e4` copilot-workspace vitest 678 passed, build and prettier pass (client only, no .NET change or run); review PASS after 1 failed round, and re-reviewed after the smoke fixes; admin browser smoke found 2 held-list bugs, fixed and re-checked; two-user browser smoke PASS: Load more to the end, Chats tab paging, search and sort, held order both directions, pin, member removed live, Viewer list, idle past token expiry. Not checked: hub reconnect, Retry after a failed load, more than 200 chats, dark mode, SQL Server. Screenshots (Copilot, Projects, expand a project; project, Chats tab; a project chat, Context panel): screenshots/project-chats-sidebar-before.png and -after.png, project-chats-editor-before.png and -after.png, project-chats-tab-after.png, project-chats-steady.gif, chat-share-box-before.png and -after.png
- **T36** `61841d09b` Workspace solution build 0 errors; unit 1539 passed, 3 skipped; integration 221 passed, 160 skipped; all 381 integration tests passed with none skipped on a throwaway SQL Server container (round 2; no query changed after); agent-ui vitest 169, copilot-workspace 700, copilot 53; builds, format and pre-review checks clean; security review PASS in 3 rounds (round 1: a stale 'saw the request' flag and a dead approval card; round 2: a live card removed on a partial read). Two-user browser smoke on the SQLite demo site with Anthropic PASS: held through approve and deny, the other user's message goes past, a new message after the request cancels it (idle and during another's reply), navigate and second tab, reload, private chat. Screenshots (Copilot > shared chat > ask for a delete, send a second message while it replies): screenshots/queued-approval-before.png, screenshots/queued-cancelled-before.png, screenshots/queued-approval-after.png, screenshots/queued-approval-member.png
- **T31** `d38101736` copilot-workspace vitest 782, agent-ui 172, copilot 53 passed; copilot-workspace and agent-ui builds, tsc and prettier pass (client only, no .NET change); pre-review checks clean; review PASS in 2 rounds (round 1: a failed read before a save could undo an archive); two-user browser smoke on the SQLite demo site PASS (own pin and archive for member and Viewers, owner dialog both choices and cancel, Archived marks and Restore by role, live update both ways, project rows and Chats tab, pinned and held lists, Viewer starter prompts and Leave, stand-in dialog shown). Not checked: SQL Server, dark mode, hub reconnect. Screenshots: screenshots/pin-archive-owner-menu-{before,after}.png (Copilot, Recent, shared chat menu), pin-archive-member-menu-{before,after}.png (Shared with me, chat menu), pin-archive-archived-{before,after}.png (sidebar, Archived), pin-archive-dialog-after.png (chat menu, Archive), viewer-empty-chat-{before,after}.png and viewer-context-panel-{before,after}.png (Projects, empty chat, Context panel), pin-archive-live.gif (member screen while the owner archives for everyone)
- **T24** `9ec5f12e1` Vitest agent-ui 194, copilot 53, copilot-workspace 804; workspace unit 1567 passed, 3 skipped; builds pass. 4 review rounds, last PASS. Two-user smoke (Anthropic, SQLite): failed once on Undo shown to a Viewer, fixed and re-smoked PASS; server refused a Viewer's edit, delete and keep (404); about-you text never reached the other user. Screenshots: chat-memory-member-before/after, chat-memory-viewer-after, chat-memory-hidden-note-after (Copilot > Shared with me > chat > Context panel > Memory); project-memory-member-before/after, project-memory-viewer-after (Copilot > Projects > project > Memory tab); project-share-picker-before/after (project > Details > Shared with > Choose).
- **T22** `7ff58f46a` Workspace solution build 0 errors; unit 1598 passed, 3 skipped; integration 222 passed, 160 skipped (opt-in SQL Server not run; no persistence code changed); review PASS in round 1. Demo site smoke on SQLite with the mail pickup folder: chat and project each shared from the screen as Viewer and Collaborator, the four saved mails read and their links opened as the recipient; a role change sent nothing, remove and re-add sent one. Screenshots: screenshots/email-chat-viewer.png and email-chat-collaborator.png (chat > Context panel > Shared with > Choose), email-project-viewer.png and email-project-collaborator.png (project > Details > Shared with > Choose).
- **Full test run, 29-12-2026, at f4138055c:** all 21 .NET test projects pass (Workspace unit 1598, 3 skipped; Core unit 3018; Agent unit 989), Workspace integration 382 of 382 on SQL Server, frontend suites core 416, agent 111, prompt 21, agent-ui 194, copilot 53, copilot-workspace 804. One core and one agent frontend test failed when every suite and the build ran at once, and passed alone.
- **Final review, fix round 1** `f683c0098` `c930eac0d` Workspace solution build 0 errors; unit 1610 passed, 3 skipped; integration 224 passed, 162 skipped; all 386 passed with none skipped on a throwaway SQL Server container (before the last change, which touches no persistence code); Agent unit 989, integration 109 passed; copilot-workspace vitest 804 and build pass; all Workspace projects pack with validation on; format and pre-review checks clean; review PASS in 2 rounds (round 1: a nullable `isArchived` broke a released public type). A suspected overwrite of approval marks by the repeated-turn repair is not real: the repair only rewrites rows that don't hold them. Two-tab smoke as the admin PASS for the archive fix, on the round 1 code; no save can be made from a tab that shows a chat as archived. Not checked: a real model on a late approval, the access re-check live, two users, a watcher's live updates in the browser.
- **Final review, fix round 2** Personal notes are left out where others can write; a bigger version, which also hid memory calls from the model's history and note text from tool results, was tried and dropped. Agent unit 1010, integration 109; Workspace unit 1628, 3 skipped, integration 224, 162 skipped (opt-in SQL Server not run; no persistence code changed); agent vitest 114; agent and agent-ui builds, format and pre-review checks clean; review PASS in 1 round. Demo site smoke on SQLite with Anthropic PASS in 8 steps: private and view-only chats use an about-you note, a Collaborator chat says it can't see it and still saves, own card shows live and after reload, stop sharing brings the notes back with no memory calls. After stop sharing the model also apologised for having said it couldn't see the note. Not checked: two signed-in users, a collaborator's own run, approval resume and a project share in the browser.
- **Limited-permissions test, 02-01-2027, at 81da72e12** Two people signed in on the demo site (SQLite, Anthropic), one in a group with one content branch, one media folder, no publish and no delete. PASS: their runs, attachments and approvals stay within their own permissions in a chat and in a Collaborative project; a Viewer can only read; removal takes effect at once; a chat never shared answers like a made-up id; 20 seconds offline during a reply catches up without a reload. Timing, median / worst: typing 20 / 170 ms, new project chat in the sidebar 325 / 638 ms, `runStarted` about 150 ms, so those targets are met; `queueChanged` not timed. The sender's message shows to others with the first output, 0.7 to 2.4 s after sending, as T17 chose so a blocked message is never shown. Not checked: chat and project memory, shared AI contexts as attachments, two people queueing.
