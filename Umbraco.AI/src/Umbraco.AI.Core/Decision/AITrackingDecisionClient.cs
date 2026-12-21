using System.Text.Encodings.Web;
using System.Text.Json;

using Microsoft.Extensions.AI;

using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Observability;

#pragma warning disable UMBRACOAI_DECISION // The decision capability is experimental
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Decision client that records usage analytics and audit entries around a decision request, by
/// delegating to the shared <see cref="IAIOperationTracker"/>. One call — however many questions it
/// carries — is one usage record. Mirrors <c>AITrackingSpeechToTextClient</c> — the non-streaming half
/// of it, since <see cref="IDecisionClient"/> has no streaming variant.
/// </summary>
internal sealed class AITrackingDecisionClient : DelegatingDecisionClient
{
    // The audit pipeline stringifies unknown objects with ToString(), so the snapshots are handed over
    // as readable JSON instead.
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IAIOperationTracker _tracker;

    public AITrackingDecisionClient(IDecisionClient innerClient, IAIOperationTracker tracker)
        : base(innerClient ?? throw new ArgumentNullException(nameof(innerClient)))
    {
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
    }

    /// <inheritdoc />
    public override async Task<DecisionResponse> GetDecisionAsync(
        DecisionRequest request,
        DecisionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var descriptor = BuildDescriptor(request);

        var tracked = await _tracker.TrackAsync(
            descriptor,
            async token =>
            {
                var response = await base.GetDecisionAsync(request, options, token);
                return new AITrackedOperationResult<DecisionResponse>
                {
                    Result = response,
                    Usage = response.Usage,
                    ResponseData = BuildResponseData(response),
                };
            },
            cancellationToken);

        return tracked.Result;
    }

    private static AIOperationDescriptor BuildDescriptor(DecisionRequest request) => new()
    {
        Capability = AICapability.Decision,
        PromptData = BuildPromptData(request),
    };

    /// <summary>
    /// Builds a descriptive prompt data JSON string for audit logging: the shared state plus one entry per
    /// question (id, kind, instructions, and the kind's own descriptions/candidates/levels).
    /// </summary>
    private static string BuildPromptData(DecisionRequest request) => JsonSerializer.Serialize(
        new
        {
            request.State,
            Contents = request.Contents?.Select(BuildContentSummary).ToList() ?? [],
            Questions = request.Questions.Select(BuildQuestionSnapshot).ToList(),
        },
        s_jsonOptions);

    /// <summary>
    /// Summarizes a request content item as its media type, name and byte size — never its data, which
    /// would bloat the audit log with image bytes.
    /// </summary>
    private static object BuildContentSummary(AIContent content) => content switch
    {
        DataContent data => new { data.MediaType, data.Name, Size = (int?)data.Data.Length },
        UriContent uri => new { uri.MediaType, Name = UriFileName(uri.Uri), Size = (int?)null },
        _ => new { MediaType = (string?)null, Name = (string?)null, Size = (int?)null, Type = (string?)content.GetType().Name },
    };

    /// <summary>
    /// The file name of an http(s) URI's path, or null for anything else — a data: URI carries its payload
    /// in the path and a relative URI has no <see cref="Uri.AbsolutePath"/>. The query string is never read.
    /// </summary>
    private static string? UriFileName(Uri uri)
        => uri.IsAbsoluteUri && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? Path.GetFileName(uri.AbsolutePath)
            : null;

    private static object BuildQuestionSnapshot(DecisionQuestion question)
    {
        var instructions = DecisionContentText.Of(question.Instructions);

        return question switch
        {
            BinaryDecisionQuestion q => new
            {
                q.Id,
                Kind = AIDecisionExceptionFactory.KindName(q.Kind),
                Instructions = instructions,
                TrueDescription = DecisionContentText.Of(q.TrueDescription),
                FalseDescription = DecisionContentText.Of(q.FalseDescription),
            },
            ChoiceDecisionQuestion q => new
            {
                q.Id,
                Kind = AIDecisionExceptionFactory.KindName(q.Kind),
                Instructions = instructions,
                Candidates = q.Candidates.Select(c => new { c.Id, Description = DecisionContentText.Of(c.Description) }).ToList(),
            },
            ScoreDecisionQuestion q => new
            {
                q.Id,
                Kind = AIDecisionExceptionFactory.KindName(q.Kind),
                Instructions = instructions,
                Levels = q.Levels.Select(l => new { l.Id, Description = DecisionContentText.Of(l.Description) }).ToList(),
            },
            _ => new { question.Id, Kind = AIDecisionExceptionFactory.KindName(question.Kind), Instructions = instructions },
        };
    }

    /// <summary>
    /// Builds a descriptive response data JSON string for audit logging: one answer per question id.
    /// </summary>
    private static string BuildResponseData(DecisionResponse response) => JsonSerializer.Serialize(
        new
        {
            response.ModelId,
            Answers = response.Answers.ToDictionary(a => a.QuestionId, BuildAnswerSnapshot),
        },
        s_jsonOptions);

    private static object BuildAnswerSnapshot(DecisionAnswer answer)
    {
        var kind = AIDecisionExceptionFactory.KindName(answer.Kind);
        object? confidence = null;
        answer.AdditionalProperties?.TryGetValue(AIDecisionAnswerProperties.Confidence, out confidence);

        return answer switch
        {
            BinaryDecisionAnswer a => new { Kind = kind, a.TrueProbability },
            ChoiceDecisionAnswer a => new { Kind = kind, Choice = a.SelectedCandidateId, Confidence = confidence, a.Probabilities },
            ScoreDecisionAnswer a => new { Kind = kind, a.Score, Confidence = confidence, a.Probabilities },
            UnansweredDecisionAnswer a => new { Kind = kind, Unanswered = true, Reason = a.Reason?.ToString().ToLowerInvariant() },
            _ => new { Kind = answer.GetType().Name },
        };
    }
}
