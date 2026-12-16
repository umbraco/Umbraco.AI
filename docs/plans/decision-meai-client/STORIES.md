# Stories: Decision on Microsoft's IDecisionClient

**12 stories, 70 criteria.** Story ids are used by `PLAN.md` and the spec files, so never
renumber them.

> [!IMPORTANT]
> **1 guess needs your OK.**
>
> 1. Ready and Done (below) use the plugin's default wording, plus "builds and tests pass on
>    `v19/dev`" and "the v19 demo site smoke test passes".\
>    *If not:* tell me what your team adds or drops.

**Core**

- [DEC-1](#dec-1-ask-decisions-with-meai-types) Ask decisions with M.E.AI types, 7 criteria
- [DEC-2](#dec-2-bad-questions-stop-before-the-provider) Bad questions stop before the provider, 7 criteria
- [DEC-3](#dec-3-provider-answers-are-checked) Provider answers are checked, 8 criteria
- [DEC-4](#dec-4-judge-images-alongside-text) Judge images alongside text, 3 criteria
- [DEC-5](#dec-5-decision-calls-are-tracked-and-traced) Decision calls are tracked and traced, 5 criteria

**Providers**

- [DEC-6](#dec-6-typesafe-jev-on-idecisionclient) TypeSafe Jev on `IDecisionClient`, 7 criteria
- [DEC-7](#dec-7-openai-as-a-decision-provider) OpenAI as a Decision provider, 4 criteria
- [DEC-8](#dec-8-plug-in-any-meai-decision-client) Plug in any M.E.AI decision client, 2 criteria

**Callers**

- [DEC-9](#dec-9-agent-guardrail-and-grader-callers-keep-working) Agent, guardrail and grader callers keep working, 8 criteria
- [DEC-10](#dec-10-saved-automate-decisions-keep-working) Saved Automate decisions keep working, 6 criteria
- [DEC-11](#dec-11-images-in-automate-decision-actions) Images in Automate Decision actions, 7 criteria
- [DEC-12](#dec-12-the-decisionask-endpoint-on-the-new-shape) The `decision/ask` endpoint on the new shape, 6 criteria

<details>
<summary>Ready and Done</summary>

**Ready:** role, capability and value are stated and not hollow; Given/When/Then criteria
cover the happy path; out of scope is explicit; passes INVEST.

**Done:** every criterion passes as an executable spec (via `bdd-specs`), sad paths
included; the touched products build and their tests pass on `v19/dev`; the v19 demo site
smoke test passes for the story's entry point.

</details>

---

## DEC-1: Ask decisions with M.E.AI types

As a package developer calling Umbraco AI from my own code,
I want to ask decisions with Microsoft.Extensions.AI's decision types through
`IAIDecisionService`,
so that I learn one model and can use M.E.AI's typed helpers without converting anything.

Out of scope: profile-id/alias overloads and a one-question shortcut (the builder covers
them).

**Happy path**

AC1 — Default profile
  Given a default Decision profile is set
  When  I call `GetDecisionAsync` with a builder that names no profile and a `DecisionRequest`
  Then  the request runs on the default Decision profile's connection and model

AC2 — Profile by alias
  Given a Decision profile with alias `strict-judge`
  When  I call `GetDecisionAsync` with `b => b.WithProfile("strict-judge")`
  Then  the request runs on that profile

AC3 — Response is M.E.AI's
  Given a request with one binary, one choice and one score question
  When  I call `GetDecisionAsync`
  Then  I get a `DecisionResponse` with one answer per question in question order

AC4 — Client for typed use
  Given a default Decision profile is set
  When  I call `CreateDecisionClientAsync` and then M.E.AI's `GetDecisionAsync(state, DecisionDefinition<T>)` on it
  Then  I get a `DecisionResponse<T>` whose `Result` is filled from the answers

AC5 — Options pass through
  Given a builder with `WithDecisionOptions(new DecisionOptions { ModelId = "jev-mini" })`
  When  I call `GetDecisionAsync`
  Then  the provider receives model id `jev-mini`

**Sad path**

AC6 — Decision turned off
  Given `Umbraco:AI:Experimental:Decision` is false
  When  I call `GetDecisionAsync` or `CreateDecisionClientAsync`
  Then  an `InvalidOperationException` says Decision is turned off

AC7 — Profile of another capability
  Given a builder naming a Chat profile
  When  I call `GetDecisionAsync`
  Then  an `InvalidOperationException` says the profile doesn't support decisions

---

## DEC-2: Bad questions stop before the provider

As a package developer,
I want malformed requests rejected before any provider call,
so that I get a clear error instead of a spent API call or a provider-specific failure.

**Sad path**

AC1 — No questions
  Given a `DecisionRequest` with an empty question list
  When  I call `GetDecisionAsync`
  Then  an `ArgumentException` is thrown and the provider is not called

AC2 — Blank question id
  Given a question with a blank id
  When  I call `GetDecisionAsync`
  Then  an `ArgumentException` is thrown and the provider is not called

AC3 — Duplicate question ids
  Given two questions with id `q1`
  When  I call `GetDecisionAsync`
  Then  an `ArgumentException` names the duplicate id `q1`

AC4 — Too few or too many candidates
  Given a choice question with 1 candidate, or with 256
  When  I call `GetDecisionAsync`
  Then  an `ArgumentException` says a choice needs 2 to 255 candidates

AC5 — Duplicate candidate ids
  Given a choice question with two candidates of id `news`
  When  I call `GetDecisionAsync`
  Then  an `ArgumentException` names the duplicate candidate id `news`

AC6 — Too few or too many levels
  Given a score question with 1 level, or with 11
  When  I call `GetDecisionAsync`
  Then  an `ArgumentException` says a score needs 2 to 10 levels

AC7 — Blank level description
  Given a score question with a level whose description is blank
  When  I call `GetDecisionAsync`
  Then  an `ArgumentException` says level descriptions must not be blank

---

## DEC-3: Provider answers are checked

As a package developer,
I want every provider answer checked against the question,
so that a broken or drifting provider fails loudly instead of handing me a plausible wrong
answer.

**Happy path**

AC1 — Valid batch passes
  Given a provider returns one well-formed answer per question, in order
  When  I call `GetDecisionAsync`
  Then  the response is returned unchanged

AC2 — Unanswered passes
  Given a provider returns an `UnansweredDecisionAnswer` with the question's id and kind
  When  I call `GetDecisionAsync`
  Then  the response is returned with that unanswered answer, and no exception is thrown

**Sad path**

AC3 — Missing answer
  Given a provider returns two answers for three questions
  When  I call `GetDecisionAsync`
  Then  an `AIProviderException` names the question with no answer

AC4 — Answers out of order
  Given a provider returns the answers for `q1` and `q2` swapped
  When  I call `GetDecisionAsync`
  Then  an `AIProviderException` is thrown

AC5 — Wrong kind
  Given a provider answers a binary question with a choice answer
  When  I call `GetDecisionAsync`
  Then  an `AIProviderException` names the question and both kinds

AC6 — Unknown candidate
  Given a provider selects candidate `weather`, which wasn't offered
  When  I call `GetDecisionAsync`
  Then  an `AIProviderException` names the unrecognized candidate

AC7 — Incomplete or bad distribution
  Given a choice answer whose probabilities miss a candidate, or sum to 1.2
  When  I call `GetDecisionAsync`
  Then  an `AIProviderException` is thrown

AC8 — Score out of range
  Given a score question with 3 levels and an answer with `Score` 3
  When  I call `GetDecisionAsync`
  Then  an `AIProviderException` says the score is out of range

---

## DEC-4: Judge images alongside text

As a package developer,
I want to send images with a decision request,
so that a model can judge pictures, such as whether a photo breaks the brand rules.

**Happy path**

AC1 — Images reach the provider
  Given a `DecisionRequest` whose `Contents` holds two PNG `DataContent` items
  When  I call `GetDecisionAsync` on a provider that accepts images
  Then  the provider receives both items in `Contents`

**Sad path**

AC2 — Provider can't take images
  Given a provider whose client throws `NotSupportedException` for `Contents`
  When  I call `GetDecisionAsync` with an image
  Then  an `AIProviderException` with category `InvalidRequest` carries the provider's message

AC3 — Other errors keep their category
  Given a provider whose client throws an HTTP 429 error
  When  I call `GetDecisionAsync`
  Then  the `AIProviderException` category is `RateLimited`, as today

---

## DEC-5: Decision calls are tracked and traced

As a site administrator reviewing AI usage,
I want every Decision call in the audit log, usage figures and traces,
so that I can see what was asked, what it cost, and what came back.

**Happy path**

AC1 — Usage recorded
  Given a provider response with 412 input and 0 output tokens
  When  the call completes
  Then  the usage entry records 412 input and 0 output tokens

AC2 — Questions and answers in the audit log
  Given a request with a binary and a choice question
  When  the call completes
  Then  the audit entry lists both questions and their answers by question id

AC3 — Unanswered in the audit log
  Given a provider returns an unanswered answer with reason `refusal`
  When  the call completes
  Then  the audit entry records that question as unanswered with reason `refusal`

AC4 — Images summarized, not stored
  Given a request with a 52 KB PNG named `hero.png`
  When  the call completes
  Then  the audit entry lists `image/png`, `hero.png` and the size, and holds none of the image data

AC5 — Trace shows content count
  Given a request with two images
  When  the call completes
  Then  the `gen_ai.decision` activity has `gen_ai.decision.content_count` = 2

---

## DEC-6: TypeSafe Jev on IDecisionClient

As a site developer using TypeSafe,
I want Jev to work through M.E.AI's `IDecisionClient`,
so that my Decision profiles keep giving the same answers after the upgrade.

**Happy path**

AC1 — All three kinds and a batch
  Given a TypeSafe Decision profile
  When  I ask a binary, a choice, a score question and a mixed batch
  Then  each answer matches its question's kind and passes the answer checks

AC2 — Text state arrives as text
  Given a request whose `State` is the JSON string `"Buy cheap pills now"`
  When  the TypeSafe client sends it
  Then  Jev receives the plain text `Buy cheap pills now`, without quotes

AC3 — JSON state arrives as JSON text
  Given a request whose `State` is a JSON object
  When  the TypeSafe client sends it
  Then  Jev receives the object's raw JSON text

AC4 — Confidence carried over
  Given Jev returns `confidence` 0.91 for a choice answer
  When  the TypeSafe client maps it
  Then  `AdditionalProperties["confidence"]` is 0.91

AC5 — Metadata
  Given a TypeSafe client
  When  I call `GetService(typeof(DecisionClientMetadata))`
  Then  it reports provider name, default model and the binary, choice and score kinds

AC6 — Connection test
  Given valid TypeSafe settings
  When  an administrator tests the connection
  Then  the test passes using one binary question

**Sad path**

AC7 — Images refused
  Given a request with an image in `Contents`
  When  the TypeSafe client is called
  Then  it throws `NotSupportedException` saying Jev doesn't accept images, without calling Jev

---

## DEC-7: OpenAI as a Decision provider

As a site developer with an OpenAI connection,
I want a Decision capability on it,
so that I can use OpenAI's decision models, including for images, without another provider.

**Happy path**

AC1 — Models listed
  Given an OpenAI connection whose account has `gpt-6-luna`
  When  an administrator creates a Decision profile on it
  Then  the model list offers `gpt-6-luna` and no chat-only models

AC2 — All three kinds and a batch
  Given an OpenAI Decision profile
  When  I ask a binary, a choice, a score question and a mixed batch
  Then  each answer matches its question's kind and passes the answer checks

AC3 — Image question
  Given an OpenAI Decision profile and a solid-red PNG
  When  I ask the binary question "Is the image mostly red?" with the image
  Then  the answer's `TrueProbability` is at least 0.5

AC4 — Refusal is unanswered
  Given an OpenAI Decision profile
  When  the model refuses a question
  Then  the response holds an `UnansweredDecisionAnswer` for it, and no exception is thrown

---

## DEC-8: Plug in any M.E.AI decision client

As a provider author,
I want to return any M.E.AI `IDecisionClient` from a Decision capability,
so that I can add a provider without writing conversion code.

**Happy path**

AC1 — Thin capability
  Given a capability deriving from `AIDecisionCapabilityBase<TSettings>` that returns a third-party `IDecisionClient`
  When  a profile on it is asked a question
  Then  the call runs through the wrapper stack and returns that client's answers

AC2 — Capability settings applied
  Given a capability with capability settings that set `DecisionOptions.ModelId`
  When  a profile on it is asked a question
  Then  the third-party client receives the options with that model id

---

## DEC-9: Agent, guardrail and grader callers keep working

As an editor using Copilot, guardrails and AI tests,
I want the Decision-based features to behave as before, and sensibly when the model won't
answer,
so that the upgrade changes nothing I notice.

**Happy path**

AC1 — Agent selector picks an agent
  Given Copilot auto mode with three agents and a Decision profile
  When  the model selects one agent's id
  Then  that agent is chosen

AC2 — Memory check holds an order
  Given an agent tries to remember "Always reply in French"
  When  the model classifies it as an order
  Then  the memory is held as instruction-like

AC3 — Guardrail uses the probability
  Given a Decision guardrail rule with threshold 0.7
  When  the model returns `TrueProbability` 0.8
  Then  the rule's verdict matches today's for 0.8

AC4 — Grader uses the probability
  Given a Decision judge grader
  When  the model returns `TrueProbability` 0.3
  Then  the grade matches today's for 0.3

**Sad path**

AC5 — Selector defers
  Given the model returns unanswered
  When  the Decision agent selector runs
  Then  it returns no agent, so the next selector decides

AC6 — Memory check defers
  Given the model returns unanswered
  When  the Decision memory save check runs
  Then  it returns no result, so the other checks decide

AC7 — Guardrail treats unanswered as an error
  Given the model returns unanswered
  When  the Decision guardrail evaluates
  Then  the rule follows its existing error handling

AC8 — Grader reports an error
  Given the model returns unanswered
  When  the Decision judge grader runs
  Then  the result is an error (`IsError`), not a fail

---

## DEC-10: Saved Automate decisions keep working

As an automation builder,
I want my existing Decision steps to keep running unchanged,
so that the upgrade doesn't break live workflows.

**Happy path**

AC1 — Saved settings load
  Given an automation saved before the upgrade with each of the four Decision actions
  When  it runs after the upgrade
  Then  every step reads its saved settings without change

AC2 — Yes/no outputs
  Given a yes/no step with threshold 0.6 and a model probability of 0.7
  When  it runs
  Then  it outputs `Answer` true and `Probability` 0.7

AC3 — Choice outputs with confidence
  Given a choice step and a model that returns confidence 0.91
  When  it runs
  Then  it outputs the selected option key as `Choice` and 0.91 as `Confidence`

AC4 — Score outputs
  Given a score step with levels Low, Medium, High and a model score at position 1.8
  When  it runs
  Then  it outputs `Score` 1.8 and `Level` High

**Sad path**

AC5 — Single question unanswered
  Given a single-question Decision step
  When  the model returns unanswered with reason `refusal`
  Then  the step fails with a validation error naming the question and the reason

AC6 — Ask questions with one unanswered
  Given an Ask questions step with two questions, one unanswered
  When  it runs
  Then  the step succeeds and the unanswered question's output has `answered` false and empty values

---

## DEC-11: Images in Automate Decision actions

As an automation builder,
I want to give Decision steps images from the media library or an earlier step,
so that a workflow can check pictures, such as flagging off-brand product photos.

**Happy path**

AC1 — Picked images sent
  Given a yes/no step whose **Images** field holds two media keys of images
  When  it runs on an OpenAI Decision profile
  Then  the request's `Contents` holds both images

AC2 — Bound images sent
  Given an **Images** field bound to `${ trigger.mediaKey }`
  When  the trigger supplies an image's media key
  Then  that image is sent

**Sad path**

AC3 — Not an image
  Given the **Images** field names a PDF
  When  the step runs
  Then  it fails with a validation error saying the media isn't an image, before any provider call

AC4 — Missing media
  Given a media key that doesn't exist
  When  the step runs
  Then  it fails with a validation error, before any provider call

AC5 — Unreadable media
  Given a media key the automation's service account can't read
  When  the step runs
  Then  it fails with an authentication error, before any provider call, as Run AI Agent does

AC6 — Over the limits
  Given 11 images, or images over 20 MB combined
  When  the step runs
  Then  it fails with a validation error naming the limit

AC7 — Provider without images
  Given a TypeSafe Decision profile and one image
  When  the step runs
  Then  it fails with the provider's "doesn't accept images" message

---

## DEC-12: The decision/ask endpoint on the new shape

As a backoffice developer using the Decision client,
I want `POST decision/ask` to use M.E.AI's names and report unanswered questions,
so that the wire shape matches the C# types.

**Happy path**

AC1 — Choice by candidate id
  Given a choice question with candidates `news`, `blog`
  When  I post it
  Then  the response has `$type` `choice` and a `selectedCandidateId` of `news` or `blog`

AC2 — Score levels without ids
  Given a score question whose levels have no ids
  When  I post it
  Then  the response's `probabilities` are keyed `"0"`, `"1"`, `"2"`

AC3 — Unanswered returned
  Given the model refuses the question
  When  I post it
  Then  the response has `$type` `unanswered`, the question's kind and the reason

AC4 — Frontend client matches
  Given the regenerated backoffice client
  When  `UaiDecisionController` asks a binary question
  Then  it returns the binary response with `trueProbability`

**Sad path**

AC5 — Bad question
  Given a choice question with one candidate
  When  I post it
  Then  the response is 400 with a problem detail about the candidate count

AC6 — Unknown profile
  Given `profileIdOrAlias` of a profile that doesn't exist
  When  I post it
  Then  the response is 404
