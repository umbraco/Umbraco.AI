using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

internal static class MemorySaveCheckTestHelpers
{
    public static AIMemorySpace UserSpace { get; } = new(AIMemorySpaceTypes.User, Guid.NewGuid());

    public static AIMemorySpace ProjectSpace { get; } = new("project", Guid.NewGuid());

    public static AIMemoryOutsideContent Outside(params string[] texts) => new(texts);

    public static AIMemorySaveCheckContext Context(
        string text,
        AIMemorySpace? space = null,
        AIMemoryOutsideContent? outside = null,
        string? userText = null)
        => new(text, space ?? UserSpace, outside ?? AIMemoryOutsideContent.None, userText);

    public static AIMemorySaveCheckCollection Collection(params IAIMemorySaveCheck[] checks)
        => new(() => checks);

    public sealed class RecordingCheck(AIMemorySaveCheckResult? answer) : IAIMemorySaveCheck
    {
        public bool Ran { get; private set; }

        public Task<AIMemorySaveCheckResult?> CheckSaveAsync(AIMemorySaveCheckContext context, CancellationToken cancellationToken = default)
        {
            Ran = true;
            return Task.FromResult(answer);
        }
    }
}
