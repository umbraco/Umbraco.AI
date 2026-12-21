# Spec: Decision on Microsoft's IDecisionClient

## Endpoints

Base path: `/umbraco/ai/management/api/v1/decision`

**`POST ask`** one question about an optional text state, on a profile or the default one.
Takes no images: it has no screen behind it, and media there would need its own permission
check.
- **200** `DecisionResponseModel` (below)
- **400** bad question, Decision turned off, profile not a Decision profile, or a provider
  error
- **404** profile id or alias not found

```ts
// Request
{
  profileIdOrAlias?: string;
  state?: string;                       // plain text, sent as a JSON string
  question:
    | { $type: "binary"; instructions: string; trueDescription?: string; falseDescription?: string }
    | { $type: "choice"; instructions: string; candidates: { id: string; description?: string }[] }
    | { $type: "score";  instructions: string; levels: { id?: string; description: string }[] };
}

// Response
type DecisionResponseModel = { modelId?: string; usage?: UsageModel } & (
  | { $type: "binary"; trueProbability: number }
  | { $type: "choice"; selectedCandidateId: string; probabilities: Record<string, number>; confidence?: number }
  | { $type: "score";  score: number; probabilities: Record<string, number>; confidence?: number }
  | { $type: "unanswered"; kind: "binary" | "choice" | "score"; reason: string }
);
```

- A score level with no `id` gets its position (`"0"`, `"1"`, ...); `probabilities` is keyed
  by level id. `score` is a 0-based position in `levels`: the provider's score, or the
  expected score from the distribution when the provider gives none. `confidence` comes from
  the answer's `confidence` property and is left out when the provider gives none.

## Rules

**Service and pipeline**
- **R1** `IAIDecisionService.GetDecisionAsync` and `CreateDecisionClientAsync` take a builder.
  With no profile set, they use the default Decision profile.
- **R2** Every question needs a unique, non-blank id. A choice question has 2 to 255
  candidates with unique, non-blank ids. A score question has 2 to 10 levels with unique ids
  and non-blank descriptions. Anything else throws `ArgumentException` before any provider
  call.
- **R3** The response has exactly one answer per question, in question order, each with the
  question's `QuestionId` and `Kind`. A missing, extra, reordered or wrong-kind answer is an
  `AIProviderException`.
- **R4** A choice answer's `SelectedCandidateId` is one of the candidate ids; its
  probabilities cover every candidate, each 0 to 1, summing to 1 within
  `max(0.02, 0.005 × count)`. Score answers follow the same rule over level ids, and a
  non-null `Score` lies between 0 and levels − 1.
- **R5** An `UnansweredDecisionAnswer` with the right `QuestionId` and `Kind` passes R3 and R4
  untouched.
- **R6** A request with `Contents` sent to a provider that can't take them fails with an
  `AIProviderException` of category `InvalidRequest` whose message names the problem
  ("TypeSafe Jev doesn't accept images").
- **R7** Audit and usage entries for a request with images list each item's media type, name
  and size, never its data.
- **R8** With `Umbraco:AI:Experimental:Decision` off, every service method throws
  `InvalidOperationException` and the endpoint returns 400, as today.

**What each caller does with "unanswered"**
- **R9** Automate's single-question actions fail the step with a validation error naming the
  question and reason.
- **R10** Automate's **Ask questions** action outputs `answered: false` for that question,
  with empty values, and still succeeds when at least one question was answered.
- **R11** The Decision guardrail treats it as an evaluator error, so the rule's existing
  error handling applies.
- **R12** The Decision judge grader reports an error result (`IsError`), not a fail.
- **R13** The Copilot agent selector and the memory save check treat it as "no opinion" and
  hand over to the next selector or check.

**Automate**
- **R14** Each of the four Decision actions has an optional **Images** field: media keys,
  media UDIs or a media picker value, comma or newline separated, with binding support.
  Automate draws it from the settings class, exactly like Run AI Agent's **Attachments**
  field, so there's no new screen to mock up.
- **R15** A reference that doesn't parse, can't be found or isn't an image fails the step
  with a validation error, before any provider call. One the automation's service account
  can't read fails it with an authentication error, as Run AI Agent does today.
- **R16** More than 10 images, or more than 20 MB combined, fails the step with a validation
  error.
- **R17** Saved automations keep working without a change: the settings keep their names and
  shapes, and the outputs keep theirs (yes/no `Answer` and `Probability`, choice `Choice` and
  `Confidence`, score `Score`, `Level` and `Confidence`).
- **R18** Choice and score `Confidence` comes from the answer's `confidence` property, or is
  empty when the provider gives none.

**Providers**
- **R19** TypeSafe answers yes/no, choice, score and a mixed batch with the same values it
  gives today for the same input.
- **R20** An OpenAI connection offers a Decision capability listing the account's
  `gpt-6-luna` models, and answers all three kinds, a mixed batch, and a yes/no question
  about an image.

## Targets

- No extra provider round trips: one HTTP call per Decision request, as today.
