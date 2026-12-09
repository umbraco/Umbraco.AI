using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Core.TaskQueue;
using Umbraco.AI.Extensions;

namespace Umbraco.AI.Core.AuditLog;

/// <summary>
/// Service implementation for AI governance tracing operations.
/// </summary>
internal sealed class AIAuditLogService : IAIAuditLogService
{
    private readonly IAIAuditLogRepository _auditLogRepository;
    private readonly IOptionsMonitor<AIAuditLogOptions> _options;
    private readonly IBackgroundTaskQueue _backgroundTaskQueue;
    private readonly ILogger<AIAuditLogService> _logger;

    public AIAuditLogService(
        IAIAuditLogRepository auditLogRepository,
        IOptionsMonitor<AIAuditLogOptions> options,
        IBackgroundTaskQueue backgroundTaskQueue,
        ILoggerFactory loggerFactory)
    {
        _auditLogRepository = auditLogRepository;
        _options = options;
        _backgroundTaskQueue = backgroundTaskQueue;
        _logger = loggerFactory.CreateLogger<AIAuditLogService>();
    }

    /// <inheritdoc />
    [Obsolete("Unused by Umbraco.AI; use QueueStartAuditLogAsync instead. Will be removed in v20.")]
    public async Task<AIAuditLog> StartAuditLogAsync(AIAuditLog auditLog,
        CancellationToken ct = default)
    {
        // The AIAuditLog.Create factory method should have already set most properties.
        // This method just handles parent ID resolution and persists to the database.

        // Set parent ID from explicit parameter or auto-detect from ambient scope
        ResolveParentFromAmbientScope(auditLog);

        // Ensure status is set to Running
        if (auditLog.Status != AIAuditLogStatus.Running)
        {
            auditLog.Status = AIAuditLogStatus.Running;
        }

        await _auditLogRepository.SaveAsync(auditLog, ct);

        _logger.LogDebug(
            "Started audit-log {AuditLogId} for {Capability} operation by user {UserId} (Parent: {ParentId})",
            auditLog.Id, auditLog.Capability, auditLog.UserId, auditLog.ParentAuditLogId);

        return auditLog;
    }

    /// <inheritdoc />
    [Obsolete("Unused by Umbraco.AI; use QueueCompleteAuditLogAsync instead. Will be removed in v20.")]
    public async Task CompleteAuditLogAsync(
        AIAuditLog audit,
        AIAuditPrompt? prompt,
        AIAuditResponse? response,
        CancellationToken ct = default)
    {

        audit.EndTime = DateTime.UtcNow;
        audit.Status = AIAuditLogStatus.Succeeded;

        CapturePromptSnapshot(audit, prompt);

        CaptureUsage(audit, response);

        if (_options.CurrentValue.PersistResponses && response?.Data != null)
        {
            var formattedResponse = FormatResponseSnapshot(response.Data, RedactToolContent, _options.CurrentValue);
            if (!string.IsNullOrEmpty(formattedResponse))
            {
                audit.ResponseSnapshot = ApplyRedactions(formattedResponse);
            }
        }

        await _auditLogRepository.SaveAsync(audit, ct);

        _logger.LogDebug(
            "Completed audit-log {AuditLogId} with status {Status} (Duration: {Duration}ms, Tokens: {TotalTokens})",
            audit.Id, AIAuditLogStatus.Succeeded, audit.Duration?.TotalMilliseconds, audit.TotalTokens);
    }

    /// <inheritdoc />
    [Obsolete("Unused by Umbraco.AI; use QueueRecordAuditLogFailureAsync instead. Will be removed in v20.")]
    public async Task RecordAuditLogFailureAsync(
        AIAuditLog audit,
        AIAuditPrompt? prompt,
        Exception exception,
        CancellationToken ct = default)
    {

        audit.EndTime = DateTime.UtcNow;

        CapturePromptSnapshot(audit, prompt);

        ApplyFailureStatus(audit, exception);

        await _auditLogRepository.SaveAsync(audit, ct);

        LogFailure(audit, exception);
    }

    /// <inheritdoc />
    public async ValueTask QueueStartAuditLogAsync(
        AIAuditLog auditLog,
        CancellationToken ct = default)
    {
        // IMPORTANT: Resolve parent ID from ambient scope NOW, before queuing,
        // because AuditScope.Current won't be available in the background worker context
        ResolveParentFromAmbientScope(auditLog);

        // Ensure status is set to Running
        if (auditLog.Status != AIAuditLogStatus.Running)
        {
            auditLog.Status = AIAuditLogStatus.Running;
        }

        // Queue the persistence operation (all business logic already resolved above)
        var workItem = new BackgroundWorkItem(
            Name: "StartAuditLog",
            CorrelationId: auditLog.Id.ToString(),
            RunAsync: async (sp, token) =>
            {
                var repository = sp.GetRequiredService<IAIAuditLogRepository>();
                await repository.SaveAsync(auditLog, token);
            });

        await _backgroundTaskQueue.QueueAsync(workItem, ct);

        _logger.LogDebug("Queued StartAuditLog for audit {AuditLogId} (Parent: {ParentId})",
            auditLog.Id, auditLog.ParentAuditLogId);
    }

    /// <inheritdoc />
    public async ValueTask QueueCompleteAuditLogAsync(
        AIAuditLog audit,
        AIAuditPrompt? prompt,
        AIAuditResponse? response,
        CancellationToken ct = default)
    {
        // Do all the business logic NOW, before queuing
        audit.EndTime = DateTime.UtcNow;
        audit.Status = AIAuditLogStatus.Succeeded;

        CapturePromptSnapshot(audit, prompt);

        CaptureUsage(audit, response);

        if (_options.CurrentValue.PersistResponses && response?.Data != null)
        {
            var formattedResponse = FormatResponseSnapshot(response.Data, RedactToolContent, _options.CurrentValue);
            if (!string.IsNullOrEmpty(formattedResponse))
            {
                audit.ResponseSnapshot = ApplyRedactions(formattedResponse);
            }
        }

        // Queue just the persistence operation
        var workItem = new BackgroundWorkItem(
            Name: "CompleteAuditLog",
            CorrelationId: audit.Id.ToString(),
            RunAsync: async (sp, token) =>
            {
                var repository = sp.GetRequiredService<IAIAuditLogRepository>();
                await repository.SaveAsync(audit, token);
            });

        await _backgroundTaskQueue.QueueAsync(workItem, ct);

        _logger.LogDebug("Queued CompleteAuditLog for audit {AuditLogId} (Duration: {Duration}ms, Tokens: {TotalTokens})",
            audit.Id, audit.Duration?.TotalMilliseconds, audit.TotalTokens);
    }

    /// <inheritdoc />
    public async ValueTask QueueRecordAuditLogFailureAsync(
        AIAuditLog audit,
        AIAuditPrompt? prompt,
        Exception exception,
        CancellationToken ct = default)
    {
        // Do all the business logic NOW, before queuing
        audit.EndTime = DateTime.UtcNow;

        CapturePromptSnapshot(audit, prompt);

        ApplyFailureStatus(audit, exception);

        // Log immediately based on options
        LogFailure(audit, exception);

        // Queue just the persistence operation
        var workItem = new BackgroundWorkItem(
            Name: "RecordAuditLogFailure",
            CorrelationId: audit.Id.ToString(),
            RunAsync: async (sp, token) =>
            {
                var repository = sp.GetRequiredService<IAIAuditLogRepository>();
                await repository.SaveAsync(audit, token);
            });

        await _backgroundTaskQueue.QueueAsync(workItem, ct);

        _logger.LogDebug("Queued RecordAuditLogFailure for audit {AuditLogId}", audit.Id);
    }

    /// <inheritdoc />
    public async Task<AIAuditLog?> GetAuditLogAsync(Guid id, CancellationToken ct = default)
        => await _auditLogRepository.GetByIdAsync(id, ct);

    /// <inheritdoc />
    public async Task<(IEnumerable<AIAuditLog>, int Total)> GetAuditLogsPagedAsync(
        AIAuditLogFilter filter,
        int skip,
        int take,
        CancellationToken ct = default)
        => await _auditLogRepository.GetPagedAsync(filter, skip, take, ct);

    /// <inheritdoc />
    public async Task<IEnumerable<AIAuditLog>> GetEntityHistoryAsync(
        string entityId,
        string entityType,
        int limit,
        CancellationToken ct = default)
        => await _auditLogRepository.GetByEntityIdAsync(entityId, entityType, limit, ct);

    /// <inheritdoc />
    public async Task<bool> DeleteAuditLogAsync(Guid id, CancellationToken ct = default)
        => await _auditLogRepository.DeleteAsync(id, ct);

    /// <inheritdoc />
    public async Task<int> CleanupOldAuditLogsAsync(CancellationToken ct = default)
    {
        await FailStaleRunningAuditLogsAsync(ct);

        var retentionDays = _options.CurrentValue.RetentionDays;
        var threshold = DateTime.UtcNow.AddDays(-retentionDays);

        int deleted = await _auditLogRepository.DeleteOlderThanAsync(threshold, ct);

        if (deleted > 0)
        {
            _logger.LogInformation(
                "Cleaned up {Count} AI traces older than {Days} days (threshold: {Threshold})",
                deleted, retentionDays, threshold);
        }

        return deleted;
    }

    // A Running audit-log is only ever completed by the process that started it, so if that process
    // stops mid-call the entry would otherwise stay Running until retention deletes it. Load-balanced
    // servers share the audit table and entries don't record their owner, so a start-time cutoff is the
    // only safe signal that the owner is gone.
    private async Task FailStaleRunningAuditLogsAsync(CancellationToken ct)
    {
        var timeoutMinutes = _options.CurrentValue.StaleRunningTimeoutMinutes;
        if (timeoutMinutes <= 0)
        {
            return;
        }

        var threshold = DateTime.UtcNow.AddMinutes(-timeoutMinutes);

        int failed = await _auditLogRepository.FailRunningOlderThanAsync(
            threshold,
            $"The operation did not complete within {timeoutMinutes} minutes and is assumed to have been "
                + "interrupted (for example, the application stopped mid-call).",
            ct);

        if (failed > 0)
        {
            _logger.LogInformation(
                "Marked {Count} AI audit-logs as failed after staying Running for over {Minutes} minutes",
                failed, timeoutMinutes);
        }
    }

    // For chat, an OperationCanceledException only reaches here when the caller's own token was
    // signalled: the error-classifying chat client turns any other one (such as an HTTP timeout)
    // into a classified provider error first.
    private static void ApplyFailureStatus(AIAuditLog audit, Exception exception)
    {
        switch (exception)
        {
            case AIGuardrailBlockedException:
                audit.Status = AIAuditLogStatus.Blocked;
                audit.ErrorCategory = AIAuditLogErrorCategory.GuardrailBlocked;
                break;
            case OperationCanceledException:
                audit.Status = AIAuditLogStatus.Cancelled;
                audit.ErrorCategory = null;
                break;
            default:
                audit.Status = AIAuditLogStatus.Failed;
                audit.ErrorCategory = CategorizeError(exception);
                break;
        }

        audit.ErrorMessage = exception.Message;
    }

    private void LogFailure(AIAuditLog audit, Exception exception)
    {
        if (!_options.CurrentValue.PersistFailureDetails)
        {
            _logger.LogDebug(
                "AuditLog {AuditLogId} failed with error: {ErrorMessage} (Duration: {Duration}ms)",
                audit.Id, exception.Message, audit.Duration?.TotalMilliseconds);
            return;
        }

        // A cancelled call (the user stopped it, or the request was aborted) is not a fault either.
        if (exception is OperationCanceledException)
        {
            _logger.LogInformation(
                "AuditLog {AuditLogId} was cancelled (Duration: {Duration}ms)",
                audit.Id, audit.Duration?.TotalMilliseconds);
            return;
        }

        // A guardrail block is a deliberate policy outcome, not a fault — no stack trace, no error.
        if (exception is AIGuardrailBlockedException)
        {
            _logger.LogWarning(
                "AuditLog {AuditLogId} was blocked by a guardrail: {ErrorMessage} (Duration: {Duration}ms)",
                audit.Id, exception.Message, audit.Duration?.TotalMilliseconds);
            return;
        }

        _logger.LogError(exception,
            "AuditLog {AuditLogId} failed with error: {ErrorMessage} (Duration: {Duration}ms)",
            audit.Id, exception.Message, audit.Duration?.TotalMilliseconds);
    }

    private static AIAuditLogErrorCategory CategorizeError(Exception exception)
    {
        // A provider error has already been classified into an AIProviderErrorCategory (see
        // ProviderErrorMapping) - map that directly instead of re-deriving a category by matching
        // substrings against its own user-facing message, which drifts whenever that message wording
        // changes and doesn't happen to contain one of the strings checked for below.
        if (exception is AIProviderException providerException)
        {
            return providerException.Category switch
            {
                AIProviderErrorCategory.Authentication => AIAuditLogErrorCategory.Authentication,
                AIProviderErrorCategory.RateLimited => AIAuditLogErrorCategory.RateLimiting,
                AIProviderErrorCategory.NotFound => AIAuditLogErrorCategory.ModelNotFound,
                AIProviderErrorCategory.InvalidRequest => AIAuditLogErrorCategory.InvalidRequest,
                AIProviderErrorCategory.Transient => AIAuditLogErrorCategory.ServerError,
                AIProviderErrorCategory.NetworkError => AIAuditLogErrorCategory.NetworkError,
                _ => AIAuditLogErrorCategory.Unknown,
            };
        }

        // Basic error categorization - can be enhanced based on exception types
        var exceptionType = exception.GetType().Name;
        var message = exception.Message.ToLower();

        if (message.Contains("unauthorized") || message.Contains("authentication") || message.Contains("api key"))
        {
            return AIAuditLogErrorCategory.Authentication;
        }

        if (message.Contains("rate limit") || message.Contains("quota"))
        {
            return AIAuditLogErrorCategory.RateLimiting;
        }

        if (message.Contains("model not found") || message.Contains("model") && message.Contains("not available"))
        {
            return AIAuditLogErrorCategory.ModelNotFound;
        }

        if (message.Contains("invalid") || message.Contains("bad request"))
        {
            return AIAuditLogErrorCategory.InvalidRequest;
        }

        if (message.Contains("server error") || message.Contains("500"))
        {
            return AIAuditLogErrorCategory.ServerError;
        }

        if (message.Contains("network") || message.Contains("timeout") || message.Contains("connection"))
        {
            return AIAuditLogErrorCategory.NetworkError;
        }

        if (message.Contains("context") && message.Contains("resolution"))
        {
            return AIAuditLogErrorCategory.ContextResolution;
        }

        if (message.Contains("tool"))
        {
            return AIAuditLogErrorCategory.ToolExecution;
        }

        return AIAuditLogErrorCategory.Unknown;
    }

    /// <summary>
    /// Formats response data for storage in the audit log.
    /// Handles ChatMessage types to include tool calls and other content types.
    /// </summary>
    private static string? FormatResponseSnapshot(object? data, Func<string, string> redact, AIAuditLogOptions options)
    {
        if (data is null)
        {
            return null;
        }

        return data switch
        {
            IEnumerable<ChatMessage> messages => AIChatMessageFormatter.FormatChatMessages(messages, redact, options),
            ChatMessage message => AIChatMessageFormatter.FormatChatMessage(message, redact, options),
            string text => text,
            _ => data.ToString()
        };
    }

    /// <summary>
    /// Fills a missing parent from the ambient <see cref="AIAuditScope"/>. A scope that belongs to this
    /// entry itself is ignored, so a top-level entry never becomes its own parent.
    /// </summary>
    private static void ResolveParentFromAmbientScope(AIAuditLog auditLog)
    {
        if (auditLog.ParentAuditLogId.HasValue)
        {
            return;
        }

        var resolvedParentId = AIAuditScope.Current?.AuditLogId;
        if (resolvedParentId.HasValue && resolvedParentId.Value != auditLog.Id)
        {
            auditLog.ParentAuditLogId = resolvedParentId.Value;
        }
    }

    /// <summary>
    /// Copies the reported token counts onto the audit entry, leaving them null when the response carried
    /// no usage at all.
    /// </summary>
    /// <remarks>
    /// Shared by the synchronous and queued completion paths, which record the same thing and previously
    /// held identical copies of this block.
    /// </remarks>
    private static void CaptureUsage(AIAuditLog audit, AIAuditResponse? response)
    {
        if (response?.Usage is null)
        {
            return;
        }

        audit.InputTokens = (int?)response.Usage.InputTokenCount;
        audit.CachedInputTokens = (int?)response.Usage.GetCachedInputTokenCount();
        audit.OutputTokens = (int?)response.Usage.OutputTokenCount;
        audit.TotalTokens = (int?)response.Usage.TotalTokenCount;
    }

    private void CapturePromptSnapshot(AIAuditLog audit, AIAuditPrompt? prompt)
    {
        var options = _options.CurrentValue;
        if (!options.PersistPrompts || prompt?.Data is null)
            return;

        var formatted = AIAuditLogFactory.FormatPromptSnapshot(prompt.Data, prompt.Capability, RedactToolContent, options);
        if (!string.IsNullOrEmpty(formatted))
        {
            audit.PromptSnapshot = ApplyRedactions(formatted);

            _logger.LogDebug("Captured prompt snapshot for audit-log {AuditLogId}: {Length} characters",
                audit.Id, audit.PromptSnapshot?.Length ?? 0);
        }
    }

    private string? ApplyRedactions(string? input)
        => AIAuditLogRedactor.ApplyRedactions(input, _options.CurrentValue.RedactionPatterns, _logger);

    // Tool arguments and results are redacted before the formatters truncate them, so a value cut at the
    // length limit can't escape a pattern that would have matched it whole.
    private string RedactToolContent(string input)
        => ApplyRedactions(input) ?? input;
}
