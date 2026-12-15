using System.Text.Json.Serialization;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The statuses the <c>remember</c> and <c>forget</c> tools answer with.
/// </summary>
internal static class AIMemoryToolStatuses
{
    public const string Saved = "saved";
    public const string Held = "held";
    public const string NotSaved = "not_saved";
    public const string Forgotten = "forgotten";
    public const string NotFound = "not_found";
}

/// <summary>
/// A memory as the tools show it to the model and the chat note.
/// </summary>
/// <param name="Id">The memory id, for the note's Undo.</param>
/// <param name="ShortId">The id the model uses in <c>replaces</c> and <c>forget</c>.</param>
/// <param name="Text">The note.</param>
/// <param name="Kind"><c>fact</c> or <c>lesson</c>.</param>
/// <param name="SpaceType">The kind of space it lives in.</param>
/// <param name="SpaceKey">The key of what owns the space.</param>
/// <param name="AgentId">The agent, for a "you + this agent" memory.</param>
/// <param name="ExpiresAt">When it stops loading.</param>
/// <param name="HoldReason">Why it is held.</param>
internal sealed record AIMemoryToolMemory(
    Guid Id,
    string ShortId,
    string Text,
    string Kind,
    string SpaceType,
    Guid SpaceKey,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? AgentId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? ExpiresAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? HoldReason);

/// <summary>
/// The other layer a memory could be moved to, for the note's Move button.
/// </summary>
/// <remarks>
/// <c>Label</c> is only a space's own name (a project's title, say). The note names the built-in layers from its
/// translation files, so the server never sends fixed English for the screen.
/// </remarks>
internal sealed record AIMemoryMoveTarget(
    string SpaceType,
    Guid SpaceKey,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? AgentId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Label);

/// <summary>
/// What <c>remember</c> answers with.
/// </summary>
internal sealed record AIRememberResult(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AIMemoryToolMemory? Memory = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AIMemoryMoveTarget? MoveTarget = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ReasonCode = null);

/// <summary>
/// What <c>forget</c> answers with.
/// </summary>
internal sealed record AIForgetResult(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AIMemoryToolMemory? Memory = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null);
