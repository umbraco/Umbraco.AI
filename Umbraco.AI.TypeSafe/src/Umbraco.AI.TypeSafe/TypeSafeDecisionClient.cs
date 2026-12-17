#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using Microsoft.Extensions.AI;

using Umbraco.AI.Core.Decision;

namespace Umbraco.AI.TypeSafe;

/// <summary>
/// Decision client for TypeSafe AI (Jev). Sends every question in a <see cref="DecisionRequest"/>,
/// keyed by its own id, to a single <c>POST {Endpoint}/v1/systemone</c> call and maps the response back
/// to a <see cref="DecisionResponse"/> with its answers in question order.
/// </summary>
/// <remarks>
/// Wire shape confirmed against a live key and <c>docs.typesafe.ai/api</c> — see
/// <c>docs/archive/decision-capability/DECISION-LOG.md</c> ("T11") and
/// <c>docs/archive/decision-capability-release/SPEC.md</c> (v18 line) ("Provider: Umbraco.AI.TypeSafe"). Jev documents
/// no maximum number of questions per request (only per-question limits — 255 choice options, 10 score
/// levels — already enforced by Core's <c>DecisionQuestionValidator</c>), so this client enforces none.
/// </remarks>
[Experimental(AIDecisionDiagnostics.DiagnosticId)]
public sealed class TypeSafeDecisionClient : IDecisionClient
{
    private const string ProviderName = "typesafe";
    private const string DefaultModel = "jev-latest";
    private const string SystemOnePath = "/v1/systemone";

    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(30);
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _httpClient;
    private readonly TypeSafeProviderSettings _settings;
    private readonly string? _modelId;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly Func<DateTimeOffset> _now;

    /// <summary>
    /// Initializes a new instance of the <see cref="TypeSafeDecisionClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client to call the TypeSafe AI API with.</param>
    /// <param name="settings">The resolved provider settings (API key, endpoint).</param>
    /// <param name="modelId">The model to send with each request.</param>
    /// <param name="delay">
    /// The delay awaited between retry attempts. Injected so retry tests can fake it instead of actually
    /// sleeping; production code passes a real <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.
    /// </param>
    /// <param name="now">
    /// The clock read when computing the wait for an HTTP-date <c>Retry-After</c> header. Injected so retry
    /// tests can pin "now" instead of racing a real clock; production code defaults to
    /// <see cref="DateTimeOffset.UtcNow"/>.
    /// </param>
    internal TypeSafeDecisionClient(
        HttpClient httpClient,
        TypeSafeProviderSettings settings,
        string? modelId,
        Func<TimeSpan, CancellationToken, Task> delay,
        Func<DateTimeOffset>? now = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _modelId = modelId;
        _delay = delay ?? throw new ArgumentNullException(nameof(delay));
        _now = now ?? (() => DateTimeOffset.UtcNow);
    }

    /// <inheritdoc />
    public async Task<DecisionResponse> GetDecisionAsync(
        DecisionRequest request,
        DecisionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Jev reads text only. Refuse before building or sending anything, so no call is spent.
        if (request.Contents is { Count: > 0 } || request.Questions.Any(HasNonTextContent))
        {
            throw new NotSupportedException(
                "TypeSafe Jev doesn't accept images or other content with a decision request, only text. "
                + "Use a provider that does, such as OpenAI.");
        }

        var requestJson = JsonSerializer.Serialize(BuildRequest(request, options), SerializerOptions);

        using var response = await SendWithRetryAsync(requestJson, BuildRequestUri(), cancellationToken);
        var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);

        var parsed = JsonSerializer.Deserialize<SystemOneResponse>(responseJson, SerializerOptions)
            ?? throw new JsonException("TypeSafe AI returned an empty response body.");

        if (parsed.Answers is null)
        {
            throw new JsonException("TypeSafe AI response did not include any answers.");
        }

        var usage = parsed.Usage is null
            ? null
            : new UsageDetails
            {
                InputTokenCount = parsed.Usage.InputTokens,
                OutputTokenCount = parsed.Usage.OutputTokens,
                TotalTokenCount = parsed.Usage.InputTokens + parsed.Usage.OutputTokens,
            };

        // Answers come back in question order. Jev's answers object is keyed, not ordered.
        var answers = new List<DecisionAnswer>();
        foreach (var question in request.Questions)
        {
            if (!parsed.Answers.TryGetValue(question.Id, out var answerElement))
            {
                throw new JsonException($"TypeSafe AI response did not include an answer for question '{question.Id}'.");
            }

            answers.Add(MapAnswer(question, answerElement));
        }

        // Keep every answer Jev returned for an id we never asked about, after the real ones, rather than
        // dropping it. Dropping it would hide it from the answer checks in Core, whose job (not this
        // adapter's) is to reject it as an extra.
        var askedIds = request.Questions.Select(q => q.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var (id, answerElement) in parsed.Answers)
        {
            if (!askedIds.Contains(id))
            {
                answers.Add(MapUnaskedAnswer(id, answerElement));
            }
        }

        return new DecisionResponse(answers)
        {
            ModelId = parsed.Model,
            Usage = usage,
            RawRepresentation = parsed,
        };
    }

    /// <inheritdoc />
    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(serviceType);

        if (serviceKey is not null)
        {
            return null;
        }

        if (serviceType == typeof(DecisionClientMetadata))
        {
            return new DecisionClientMetadata(
                ProviderName,
                new Uri(BuildEndpoint()),
                _modelId ?? DefaultModel,
                [DecisionKind.Binary, DecisionKind.Choice, DecisionKind.Score]);
        }

        if (serviceType == typeof(HttpClient))
        {
            return _httpClient;
        }

        return serviceType.IsInstanceOfType(this) ? this : null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // The HttpClient came from IHttpClientFactory; its handler is pooled/disposed by the factory,
        // not by this client, matching the rest of this codebase's provider clients.
    }

    private string BuildEndpoint()
        => string.IsNullOrWhiteSpace(_settings.Endpoint)
            ? "https://api.typesafe.ai"
            : _settings.Endpoint.TrimEnd('/');

    private Uri BuildRequestUri()
    {
        return new Uri($"{BuildEndpoint()}{SystemOnePath}");
    }

    /// <summary>
    /// Builds the request body. Jev's <c>state</c> is text. A JSON string state is sent as its plain text
    /// (no quotes), any other JSON as its raw text, and a request with no state falls back to the first
    /// question's instructions — Jev requires a state, but <see cref="DecisionRequest.State"/> is optional.
    /// </summary>
    private SystemOneRequest BuildRequest(DecisionRequest request, DecisionOptions? options) => new()
    {
        State = BuildState(request),
        Model = options?.ModelId ?? _modelId ?? DefaultModel,
        Questions = request.Questions.ToDictionary(q => q.Id, BuildQuestion),
    };

    private static string BuildState(DecisionRequest request)
    {
        if (request.State is { } state && state.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
        {
            return state.ValueKind == JsonValueKind.String ? state.GetString() ?? string.Empty : state.GetRawText();
        }

        return TextOf(request.Questions[0].Instructions);
    }

    /// <summary>Whether any text part of <paramref name="question"/> holds something other than <see cref="TextContent"/>.</summary>
    private static bool HasNonTextContent(DecisionQuestion question)
    {
        static bool NotText(IList<AIContent>? contents) => contents is not null && contents.Any(c => c is not TextContent);

        return NotText(question.Instructions) || question switch
        {
            BinaryDecisionQuestion binary => NotText(binary.TrueDescription) || NotText(binary.FalseDescription),
            ChoiceDecisionQuestion choice => choice.Candidates.Any(c => NotText(c.Description)),
            ScoreDecisionQuestion score => score.Levels.Any(l => NotText(l.Description)),
            _ => false,
        };
    }

    private static SystemOneQuestion BuildQuestion(DecisionQuestion question) => question switch
    {
        BinaryDecisionQuestion binary => new SystemOneQuestion
        {
            Type = "noul",
            Instructions = TextOf(binary.Instructions),
            Criteria = BuildBinaryCriteria(binary),
        },
        ChoiceDecisionQuestion choice => new SystemOneQuestion
        {
            Type = "choice",
            Instructions = TextOf(choice.Instructions),
            Criteria = BuildChoiceCriteria(choice.Candidates),
        },
        ScoreDecisionQuestion score => new SystemOneQuestion
        {
            Type = "score",
            Instructions = TextOf(score.Instructions),
            Criteria = score.Levels.Select(l => TextOf(l.Description)).ToArray(),
        },
        _ => throw new NotSupportedException($"Unsupported decision question type '{question.GetType().Name}'."),
    };

    /// <summary>
    /// Builds the <c>criteria</c> object for a <c>noul</c> question. Jev's validator rejects an explicit
    /// <c>"criteria": null</c>, so the whole property is omitted (returns <see langword="null"/>) unless
    /// either description is actually set.
    /// </summary>
    private static Dictionary<string, string>? BuildBinaryCriteria(BinaryDecisionQuestion question)
    {
        var trueText = TextOf(question.TrueDescription);
        var falseText = TextOf(question.FalseDescription);

        if (trueText.Length == 0 && falseText.Length == 0)
        {
            return null;
        }

        var criteria = new Dictionary<string, string>();
        if (trueText.Length > 0)
        {
            criteria["true"] = trueText;
        }

        if (falseText.Length > 0)
        {
            criteria["false"] = falseText;
        }

        return criteria;
    }

    /// <summary>
    /// Builds the <c>criteria</c> object for a <c>choice</c> question as a <see cref="JsonObject"/> rather
    /// than a <see cref="Dictionary{TKey,TValue}"/>, to guarantee the candidates are serialized in the same
    /// order they were declared in.
    /// </summary>
    private static JsonObject BuildChoiceCriteria(IReadOnlyList<DecisionCandidate> candidates)
    {
        var criteria = new JsonObject();
        foreach (var candidate in candidates)
        {
            criteria[candidate.Id] = TextOf(candidate.Description);
        }

        return criteria;
    }

    /// <summary>The text of every <see cref="TextContent"/> in <paramref name="contents"/>, joined by new lines.</summary>
    private static string TextOf(IList<AIContent>? contents)
        => contents is null
            ? string.Empty
            : string.Join('\n', contents.OfType<TextContent>().Select(t => t.Text).Where(t => !string.IsNullOrEmpty(t)));

    private async Task<HttpResponseMessage> SendWithRetryAsync(string requestJson, Uri requestUri, CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(requestJson, Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);

            var response = await _httpClient.SendAsync(request, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return response;
            }

            var canRetry = attempt < maxAttempts && IsRetryableStatus(response.StatusCode);
            if (!canRetry)
            {
                var statusCode = response.StatusCode;
                string body;
                try
                {
                    body = await response.Content.ReadAsStringAsync(cancellationToken);
                }
                finally
                {
                    response.Dispose();
                }

                throw new HttpRequestException(
                    $"TypeSafe AI returned {(int)statusCode} ({statusCode}). {body}",
                    inner: null,
                    statusCode: statusCode);
            }

            var delay = GetRetryDelay(response, attempt);
            response.Dispose();
            await _delay(delay, cancellationToken);
        }

        // Unreachable: every iteration either returns a success response or throws.
        throw new InvalidOperationException("TypeSafe AI retry loop exited without a response.");
    }

    /// <summary>429 (rate limited) and 529 (Jev's overload status) are the only retried statuses.</summary>
    private static bool IsRetryableStatus(HttpStatusCode statusCode)
        => statusCode == HttpStatusCode.TooManyRequests || (int)statusCode == 529;

    /// <summary>
    /// Honors <c>Retry-After</c> (seconds or an HTTP-date), falling back to exponential backoff when it's
    /// absent. Either source is capped at <see cref="MaxRetryDelay"/> so a hostile or buggy header can't
    /// stall a request indefinitely.
    /// </summary>
    private TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta)
        {
            return Clamp(delta);
        }

        if (retryAfter?.Date is { } date)
        {
            var wait = date - _now();
            return Clamp(wait > TimeSpan.Zero ? wait : TimeSpan.Zero);
        }

        return Clamp(TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)));
    }

    private static TimeSpan Clamp(TimeSpan delay)
        => delay > MaxRetryDelay ? MaxRetryDelay : delay < TimeSpan.Zero ? TimeSpan.Zero : delay;

    private static DecisionAnswer MapAnswer(DecisionQuestion question, JsonElement answer) => question switch
    {
        BinaryDecisionQuestion => new BinaryDecisionAnswer(question.Id, GetRequiredDouble(answer, "noul"))
        {
            RawRepresentation = answer,
        },
        ChoiceDecisionQuestion choice => WithConfidence(
            new ChoiceDecisionAnswer(
                question.Id,
                GetRequiredString(answer, "choice"),
                BuildChoiceProbabilities(choice, answer))
            {
                RawRepresentation = answer,
            },
            answer),
        ScoreDecisionQuestion score => WithConfidence(
            new ScoreDecisionAnswer(
                question.Id,
                GetRequiredDouble(answer, "score"),
                BuildScoreProbabilities(score, answer))
            {
                RawRepresentation = answer,
            },
            answer),
        _ => throw new NotSupportedException($"Unsupported decision question type '{question.GetType().Name}'."),
    };

    /// <summary>
    /// Maps an answer keyed by an id Jev returned that wasn't among the questions we asked, using the
    /// answer's own <c>type</c> field — Jev's wire format always includes one (see docs.typesafe.ai/api,
    /// "Answer types") — rather than a question's expected shape, since there is no matching question to
    /// consult. Mapping it, rather than dropping it, is what lets Core's answer checks see and reject it
    /// as an answer to a question that was never asked; see ARCHITECTURE.md's "Checks". With no question
    /// to validate against, probabilities pass through exactly as Jev reported them, keyed by Jev's own
    /// keys — no gap-filling, no dropping.
    /// </summary>
    private static DecisionAnswer MapUnaskedAnswer(string id, JsonElement answer)
    {
        var type = GetRequiredString(answer, "type");
        return type switch
        {
            "noul" => new BinaryDecisionAnswer(id, GetRequiredDouble(answer, "noul"))
            {
                RawRepresentation = answer,
            },
            "choice" => WithConfidence(
                new ChoiceDecisionAnswer(id, GetRequiredString(answer, "choice"), ToProbabilities(GetStringKeyedDoubles(answer, "probabilities")))
                {
                    RawRepresentation = answer,
                },
                answer),
            "score" => WithConfidence(
                new ScoreDecisionAnswer(id, GetRequiredDouble(answer, "score"), ToProbabilities(GetStringKeyedDoubles(answer, "probabilities")))
                {
                    RawRepresentation = answer,
                },
                answer),
            _ => throw new JsonException($"TypeSafe AI answered with an unrecognized type '{type}'."),
        };
    }

    /// <summary>
    /// Carries Jev's <c>confidence</c>, when it sent one, in the answer's
    /// <see cref="DecisionAnswer.AdditionalProperties"/> under <see cref="AIDecisionAnswerProperties.Confidence"/>.
    /// </summary>
    private static TAnswer WithConfidence<TAnswer>(TAnswer answer, JsonElement element)
        where TAnswer : DecisionAnswer
    {
        if (GetOptionalDouble(element, "confidence") is { } confidence)
        {
            answer.AdditionalProperties = new AdditionalPropertiesDictionary
            {
                [AIDecisionAnswerProperties.Confidence] = confidence,
            };
        }

        return answer;
    }

    /// <summary>
    /// Builds a <c>choice</c> answer's probability distribution in candidate order: one entry per
    /// candidate, 0 for any Jev omitted — Jev only reports non-zero entries, and the answer check requires
    /// the distribution to cover every candidate — followed by any key Jev reported outside the candidates
    /// (a contract violation the answer check, not this adapter, rejects).
    /// </summary>
    private static List<DecisionProbability> BuildChoiceProbabilities(ChoiceDecisionQuestion question, JsonElement answer)
    {
        var reported = GetStringKeyedDoubles(answer, "probabilities");
        var probabilities = question.Candidates
            .Select(c => new DecisionProbability(c.Id, reported.GetValueOrDefault(c.Id)))
            .ToList();

        var candidateIds = question.Candidates.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        probabilities.AddRange(reported.Where(p => !candidateIds.Contains(p.Key)).Select(p => new DecisionProbability(p.Key, p.Value)));

        return probabilities;
    }

    /// <summary>
    /// Builds a <c>score</c> answer's probability distribution. Jev keys it by 0-based level position;
    /// each position maps to the level id at that position, with 0 for any Jev omitted. A position
    /// outside the levels (a contract violation the answer check rejects) is kept under its own number.
    /// </summary>
    private static List<DecisionProbability> BuildScoreProbabilities(ScoreDecisionQuestion question, JsonElement answer)
    {
        var reported = GetIntKeyedDoubles(answer, "probabilities");
        var probabilities = question.Levels
            .Select((level, index) => new DecisionProbability(level.Id, reported.GetValueOrDefault(index)))
            .ToList();

        probabilities.AddRange(
            reported.Where(p => p.Key < 0 || p.Key >= question.Levels.Count)
                .Select(p => new DecisionProbability(p.Key.ToString(CultureInfo.InvariantCulture), p.Value)));

        return probabilities;
    }

    private static List<DecisionProbability> ToProbabilities(Dictionary<string, double> reported)
        => reported.Select(p => new DecisionProbability(p.Key, p.Value)).ToList();

    private static double GetRequiredDouble(JsonElement answer, string propertyName)
        => answer.TryGetProperty(propertyName, out var value)
            ? value.GetDouble()
            : throw new JsonException($"TypeSafe AI answer is missing the required '{propertyName}' field.");

    private static double? GetOptionalDouble(JsonElement answer, string propertyName)
        => answer.TryGetProperty(propertyName, out var value) ? value.GetDouble() : null;

    private static string GetRequiredString(JsonElement answer, string propertyName)
        => answer.TryGetProperty(propertyName, out var value) && value.GetString() is { } str
            ? str
            : throw new JsonException($"TypeSafe AI answer is missing the required '{propertyName}' field.");

    private static Dictionary<string, double> GetStringKeyedDoubles(JsonElement answer, string propertyName)
    {
        if (!answer.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException($"TypeSafe AI answer is missing the required '{propertyName}' field.");
        }

        var result = new Dictionary<string, double>();
        foreach (var property in element.EnumerateObject())
        {
            result[property.Name] = property.Value.GetDouble();
        }

        return result;
    }

    /// <summary>
    /// Reads <paramref name="propertyName"/> as a map keyed by 0-based level index. A key that isn't an
    /// integer is a malformed response, not a level we can silently ignore, so it throws rather than being
    /// skipped.
    /// </summary>
    private static Dictionary<int, double> GetIntKeyedDoubles(JsonElement answer, string propertyName)
    {
        var result = new Dictionary<int, double>();
        foreach (var (key, value) in GetStringKeyedDoubles(answer, propertyName))
        {
            if (!int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
            {
                throw new JsonException($"TypeSafe AI answer's '{propertyName}' contains a non-integer key '{key}'.");
            }

            result[index] = value;
        }

        return result;
    }

    private sealed class SystemOneRequest
    {
        [JsonPropertyName("state")]
        public required string State { get; init; }

        [JsonPropertyName("model")]
        public required string Model { get; init; }

        [JsonPropertyName("questions")]
        public required Dictionary<string, SystemOneQuestion> Questions { get; init; }
    }

    private sealed class SystemOneQuestion
    {
        [JsonPropertyName("type")]
        public required string Type { get; init; }

        [JsonPropertyName("instructions")]
        public required string Instructions { get; init; }

        /// <summary>
        /// Left <see langword="null"/> to omit the property entirely — Jev rejects an explicit
        /// <c>"criteria": null</c> for a <c>noul</c> question.
        /// </summary>
        [JsonPropertyName("criteria")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public object? Criteria { get; init; }
    }

    private sealed class SystemOneResponse
    {
        [JsonPropertyName("model")]
        public string? Model { get; init; }

        [JsonPropertyName("answers")]
        public Dictionary<string, JsonElement>? Answers { get; init; }

        [JsonPropertyName("usage")]
        public SystemOneUsage? Usage { get; init; }
    }

    private sealed class SystemOneUsage
    {
        [JsonPropertyName("input_tokens")]
        public long InputTokens { get; init; }

        [JsonPropertyName("output_tokens")]
        public long OutputTokens { get; init; }
    }
}
