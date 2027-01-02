using System.ComponentModel;
using System.Globalization;

using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Core.Tools;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.RuntimeContext;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The <c>remember</c> and <c>forget</c> functions an agent with memory on is offered. One instance serves one run.
/// </summary>
internal sealed class AIMemoryTools
{
    internal const string RememberName = "remember";
    internal const string ForgetName = "forget";

    private const string AboutYouLayer = "about_you";
    private const string SpaceLayer = "space";

    // For a chat other people can write in, where the run doesn't see the "about you" notes saved earlier.
    private const string AboutYouElsewhere =
        "'about you' notes saved earlier can't be changed from this chat; the user can in the 'Your AI memory' list in their user profile";

    private const string AboutYouFull =
        "'about you' memory is full; the user can make room in the 'Your AI memory' list in their user profile";

    private readonly IAIMemoryService _memoryService;
    private readonly AIMemorySaveCheckCollection _saveChecks;
    private readonly IAIRuntimeContextAccessor _runtimeContextAccessor;
    private readonly IAIEntityContextHelper _entityContextHelper;
    private readonly AIMemoryToolsRun _run;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIMemoryTools"/> class.
    /// </summary>
    public AIMemoryTools(
        IAIMemoryService memoryService,
        AIMemorySaveCheckCollection saveChecks,
        IAIRuntimeContextAccessor runtimeContextAccessor,
        IAIEntityContextHelper entityContextHelper,
        AIMemoryToolsRun run)
    {
        _memoryService = memoryService;
        _saveChecks = saveChecks;
        _runtimeContextAccessor = runtimeContextAccessor;
        _entityContextHelper = entityContextHelper;
        _run = run;
    }

    /// <summary>
    /// Creates the tools to offer the model.
    /// </summary>
    public IReadOnlyList<AITool> CreateTools()
        =>
        [
            AIFunctionFactory.Create(
                RememberAsync,
                RememberName,
                "Saves a short note the user would want kept between chats. Update or merge an overlapping memory with 'replaces' rather than saving a near-copy."),
            AIFunctionFactory.Create(
                ForgetAsync,
                ForgetName,
                "Forgets a memory the user asks you to forget.")
        ];

    /// <summary>
    /// Saves a memory.
    /// </summary>
    public async Task<AIRememberResult> RememberAsync(
        [Description("The note, at most 300 characters.")] string text,
        [Description("'about_you' for facts about the user, or 'space' for this project, chat or agent.")] string layer,
        [Description("'fact' (default) or 'lesson': what worked, saved when the user confirms a result. Lessons go in 'space' only.")] string? kind = null,
        [Description("Optional date (YYYY-MM-DD) after which the memory stops applying.")] string? expires = null,
        [Description("Short ids of up to 10 memories this one updates or merges, from the same layer.")] string[]? replaces = null,
        CancellationToken cancellationToken = default)
    {
        var space = layer switch
        {
            AboutYouLayer => _run.AboutYouSpace,
            SpaceLayer => _run.Space,
            _ => null
        };

        if (layer is not (AboutYouLayer or SpaceLayer))
        {
            return NotSaved("layer must be 'about_you' or 'space'");
        }

        if (layer == AboutYouLayer && !_run.AboutYouAllowed)
        {
            return NotSaved("'about you' memory isn't available for this agent or user; use layer 'space'", "about-you-not-allowed");
        }

        if (space is null)
        {
            return NotSaved("this chat has no memory space", "no-space");
        }

        if (!TryParseKind(kind, out var memoryKind))
        {
            return NotSaved("kind must be 'fact' or 'lesson'");
        }

        if (memoryKind == AIMemoryKind.Lesson && layer == AboutYouLayer)
        {
            return NotSaved(AIMemoryOperationStatus.LessonInAboutYou);
        }

        if (!TryParseExpires(expires, out var expiresAt))
        {
            return NotSaved("expires must be a date like 2027-01-31");
        }

        // Refuse text the service would refuse anyway, before a check (which may call a model) runs.
        if (string.IsNullOrWhiteSpace(text))
        {
            return NotSaved(AIMemoryOperationStatus.EmptyText);
        }

        if (text.Trim().Length > AIMemoryLimits.MaxTextLength)
        {
            return NotSaved(AIMemoryOperationStatus.TextTooLong);
        }

        var map = new AIShortIdMap(_run.VisibleMemories.Select(m => m.Id));
        var replaceIds = new List<Guid>();
        foreach (var shortId in (replaces ?? []).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var resolved = map.ResolveShortId(shortId);
            if (!resolved.Success)
            {
                return NotSaved(resolved.Status == AIShortIdStatus.Ambiguous
                    ? $"'{shortId}' matches more than one memory; use a longer id"
                    : _run.AboutYouHidden
                        ? $"'{shortId}' isn't a memory you can see. {AboutYouElsewhere}"
                        : $"'{shortId}' isn't a memory you can see");
            }

            replaceIds.Add(resolved.Result);
        }

        var turn = AIMemoryOutsideContentBuilder.Build(
            FunctionInvokingChatClient.CurrentContext?.Messages,
            _runtimeContextAccessor.Context,
            _entityContextHelper,
            _run.MemoryBlockResourceId);

        var check = await _saveChecks.CheckSaveAsync(
            new AIMemorySaveCheckContext(text, space, turn.OutsideContent, turn.UserText),
            cancellationToken).ConfigureAwait(false);
        if (check.Outcome == AIMemorySaveCheckOutcome.NotSaved)
        {
            return NotSaved(check.Reason ?? "the text can't be saved", check.Reason);
        }

        var held = check.Outcome == AIMemorySaveCheckOutcome.Held;
        var saved = await _memoryService.SaveMemoryAsync(
            new AIMemorySaveRequest
            {
                Space = space,
                Text = text,
                Kind = memoryKind,
                ExpiresAt = expiresAt,
                HoldReason = held ? check.Reason ?? "held" : null,
                Replaces = replaceIds
            },
            _run.UserKey,
            cancellationToken).ConfigureAwait(false);

        if (!saved.Success || saved.Result is null)
        {
            // "Merge or forget" is no help where the model can't see the notes that fill the space.
            return saved.Status == AIMemoryOperationStatus.Full && layer == AboutYouLayer && _run.AboutYouHidden
                ? NotSaved(AboutYouFull, CodeFor(saved.Status))
                : NotSaved(saved.Status);
        }

        var memory = saved.Result;
        if (!held)
        {
            _run.VisibleMemories.RemoveAll(m => replaceIds.Contains(m.Id));
            _run.VisibleMemories.Add(memory);
        }

        return new AIRememberResult(
            held ? AIMemoryToolStatuses.Held : AIMemoryToolStatuses.Saved,
            ToToolMemory(memory),
            held ? memory.HoldReason : null,
            MoveTargetFor(layer));
    }

    /// <summary>
    /// Forgets a memory the run can see.
    /// </summary>
    public async Task<AIForgetResult> ForgetAsync(
        [Description("The short id of the memory to forget.")] string id,
        CancellationToken cancellationToken = default)
    {
        var map = new AIShortIdMap(_run.VisibleMemories.Select(m => m.Id));
        var resolved = map.ResolveShortId(id);
        if (!resolved.Success)
        {
            return new AIForgetResult(
                AIMemoryToolStatuses.NotFound,
                Reason: resolved.Status == AIShortIdStatus.Ambiguous
                    ? $"'{id}' matches more than one memory; use a longer id"
                    : _run.AboutYouHidden ? AboutYouElsewhere : null);
        }

        var forgotten = await _memoryService.ForgetMemoryAsync(resolved.Result, _run.UserKey, cancellationToken).ConfigureAwait(false);
        if (!forgotten.Success || forgotten.Result is null)
        {
            return new AIForgetResult(AIMemoryToolStatuses.NotFound);
        }

        _run.VisibleMemories.RemoveAll(m => m.Id == resolved.Result);
        return new AIForgetResult(AIMemoryToolStatuses.Forgotten, ToToolMemory(forgotten.Result));
    }

    private AIMemoryToolMemory ToToolMemory(AIMemory memory)
    {
        // A memory that isn't in the visible list yet (a held one) still gets the id it would have there.
        var ids = _run.VisibleMemories.Select(m => m.Id).Append(memory.Id);
        return new AIMemoryToolMemory(
            memory.Id,
            new AIShortIdMap(ids).GetShortId(memory.Id),
            memory.Text,
            memory.Kind == AIMemoryKind.Lesson ? "lesson" : "fact",
            memory.SpaceType,
            memory.SpaceKey,
            memory.AgentId,
            memory.ExpiresAt,
            memory.HoldReason);
    }

    // The other layer, so the note can offer Move. None when that layer is "about you" and it isn't allowed.
    // A move into "about you" carries the run's agent: a chat or project memory has none of its own, and the
    // server needs one to check the agent's mode allows "about you".
    private AIMemoryMoveTarget? MoveTargetFor(string layer)
    {
        if (layer == AboutYouLayer)
        {
            return _run.Space is { } space
                ? new AIMemoryMoveTarget(space.SpaceType, space.SpaceKey, space.AgentId, LabelFor(space))
                : null;
        }

        return _run.AboutYouAllowed
            ? new AIMemoryMoveTarget(_run.AboutYouSpace.SpaceType, _run.AboutYouSpace.SpaceKey, _run.AgentId, null)
            : null;
    }

    // Only a space's own name; the note words the built-in layers itself.
    private static string? LabelFor(AIMemorySpace space) => space.DisplayName;

    // A call the model got wrong (a bad layer or date). The note just says it wasn't saved.
    private static AIRememberResult NotSaved(string reason) => NotSaved(reason, "invalid-call");

    // Reason is English for the model; ReasonCode is what the note looks up in its translation files.
    private static AIRememberResult NotSaved(string reason, string? code)
        => new(AIMemoryToolStatuses.NotSaved, Reason: reason, ReasonCode: code);

    private static AIRememberResult NotSaved(AIMemoryOperationStatus status)
        => NotSaved(ReasonFor(status), CodeFor(status));

    private static string CodeFor(AIMemoryOperationStatus status) => status switch
    {
        AIMemoryOperationStatus.EmptyText => "empty-text",
        AIMemoryOperationStatus.TextTooLong => "text-too-long",
        AIMemoryOperationStatus.Full => "full",
        AIMemoryOperationStatus.LessonInAboutYou => "lesson-in-about-you",
        AIMemoryOperationStatus.AboutYouNotAllowed => "about-you-not-allowed",
        AIMemoryOperationStatus.InvalidReplaces => "invalid-replaces",
        AIMemoryOperationStatus.Cancelled => "cancelled",
        AIMemoryOperationStatus.MemoryHeld => "memory-held",
        _ => "failed"
    };

    private static bool TryParseKind(string? kind, out AIMemoryKind result)
    {
        result = AIMemoryKind.Fact;
        switch (kind?.Trim().ToLowerInvariant())
        {
            case null or "" or "fact":
                return true;
            case "lesson":
                result = AIMemoryKind.Lesson;
                return true;
            default:
                return false;
        }
    }

    // The memory applies through the end of the date, so it stops loading at the start of the next day (UTC).
    private static bool TryParseExpires(string? expires, out DateTime? expiresAt)
    {
        expiresAt = null;
        if (string.IsNullOrWhiteSpace(expires))
        {
            return true;
        }

        if (!DateTime.TryParseExact(expires.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date))
        {
            return false;
        }

        expiresAt = date.AddDays(1);
        return true;
    }

    private static string ReasonFor(AIMemoryOperationStatus status) => status switch
    {
        AIMemoryOperationStatus.EmptyText => "the text is empty",
        AIMemoryOperationStatus.TextTooLong => $"the text is over {AIMemoryLimits.MaxTextLength} characters",
        AIMemoryOperationStatus.Full => "memory is full: merge or forget something first",
        AIMemoryOperationStatus.LessonInAboutYou => "lessons belong in the space layer, not 'about you'",
        AIMemoryOperationStatus.AboutYouNotAllowed => "'about you' memory isn't available for this agent or user",
        AIMemoryOperationStatus.InvalidReplaces => $"replaces must be up to {AIMemoryLimits.MaxReplaces} active memories you can see, in the same layer",
        AIMemoryOperationStatus.Cancelled => "the save was cancelled",
        AIMemoryOperationStatus.MemoryHeld => "a held memory can't be changed until the user keeps it",
        _ => "the memory couldn't be saved"
    };
}
