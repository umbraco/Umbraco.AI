using System.Text.Json;

using Microsoft.Extensions.AI;

using Moq;

using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.RuntimeContext;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

/// <summary>
/// A space type that anyone may read and write, to stand in for an add-on's project space.
/// </summary>
internal sealed class OpenProjectMemorySpaceResolver : IAIMemorySpaceResolver
{
    public const string SpaceType = "project";

    public IReadOnlyCollection<string> SpaceTypes { get; } = [SpaceType];

    public Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
        => Task.FromResult<AIMemorySpace?>(null);

    public Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
}

/// <summary>
/// The real <see cref="AIMemoryTools"/> over the real <see cref="AIMemoryService"/> and the built-in rules check, driven
/// through a real <see cref="FunctionInvokingChatClient"/> so <c>CurrentContext</c> carries the run's messages.
/// </summary>
internal sealed class MemoryToolsHarness
{
    private readonly Mock<IAIRuntimeContextAccessor> _accessor = new();

    public MemoryToolsHarness(
        AIMemorySpace? space = null,
        bool aboutYouAllowed = true,
        MemoryServiceHarness? memory = null,
        Guid? memoryBlockResourceId = null,
        bool aboutYouHidden = false,
        params IAIMemorySaveCheck[] extraChecks)
    {
        Memory = memory ?? new MemoryServiceHarness(new OpenProjectMemorySpaceResolver());
        RuntimeContext = new AIRuntimeContext([]);
        _accessor.Setup(a => a.Context).Returns(RuntimeContext);

        Entity.Setup(e => e.FormatForLlm(It.IsAny<AISerializedEntity>())).Returns("entity");
        Entity.Setup(e => e.FormatElementForLlm(It.IsAny<AISerializedEntity>())).Returns("element");

        Run = new AIMemoryToolsRun
        {
            UserKey = Memory.UserKey,
            AgentId = (space ?? Memory.PrivateSpace).AgentId,
            Space = space ?? Memory.PrivateSpace,
            AboutYouAllowed = aboutYouAllowed,
            AboutYouHidden = aboutYouHidden,
            MemoryBlockResourceId = memoryBlockResourceId
        };

        var checks = new AIMemorySaveCheckCollection(() => [new AIMemoryRulesCheck(), .. extraChecks]);
        Tools = new AIMemoryTools(Memory.Service, checks, _accessor.Object, Entity.Object, Run);
    }

    public MemoryServiceHarness Memory { get; }

    public AIMemoryToolsRun Run { get; }

    public AIRuntimeContext RuntimeContext { get; }

    public Mock<IAIEntityContextHelper> Entity { get; } = new();

    public AIMemoryTools Tools { get; }

    /// <summary>
    /// Makes the memory visible to the run, as the provider does for the ones it injected.
    /// </summary>
    public AIMemory Show(AIMemory memory)
    {
        Run.VisibleMemories.Add(memory);
        return memory;
    }

    public string ShortId(AIMemory memory) => new Core.Tools.AIShortIdMap(Run.VisibleMemories.Select(m => m.Id)).GetShortId(memory.Id);

    /// <summary>
    /// A turn that starts with the user's message only.
    /// </summary>
    public static ChatMessage[] UserTurn(string text = "hello") => [new ChatMessage(ChatRole.User, text)];

    /// <summary>
    /// A turn whose first step read a tool result before the model answered.
    /// </summary>
    public static ChatMessage[] TurnThatReadAToolResult(string toolResult)
        =>
        [
            new ChatMessage(ChatRole.User, "look at the page"),
            new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("read-1", "read_page")]),
            new ChatMessage(ChatRole.Tool, [new FunctionResultContent("read-1", toolResult)])
        ];

    /// <summary>
    /// Has the model call one tool with these arguments, and returns the tool's answer as JSON.
    /// </summary>
    public async Task<JsonElement> CallAsync(string tool, object arguments, IEnumerable<ChatMessage>? history = null)
        => (await CallSequenceAsync(history, (tool, arguments))).Single();

    /// <summary>
    /// Has the model call the tools one after the other within one turn, and returns each answer as JSON.
    /// </summary>
    public async Task<IReadOnlyList<JsonElement>> CallSequenceAsync(IEnumerable<ChatMessage>? history, params (string Tool, object Arguments)[] calls)
    {
        var inner = new ScriptedChatClient(calls);
        using var client = new FunctionInvokingChatClient(inner);

        var response = await client.GetResponseAsync(
            (history ?? UserTurn()).ToList(),
            new ChatOptions { Tools = [.. Tools.CreateTools()] });

        return response.Messages
            .SelectMany(m => m.Contents.OfType<FunctionResultContent>())
            .Where(r => r.CallId.StartsWith("tool-", StringComparison.Ordinal))
            .Select(r => JsonSerializer.SerializeToElement(r.Result))
            .ToList();
    }

    public static string Status(JsonElement result) => result.GetProperty("status").GetString()!;

    public static string? Reason(JsonElement result)
        => result.TryGetProperty("reason", out var reason) ? reason.GetString() : null;

    private sealed class ScriptedChatClient((string Tool, object Arguments)[] calls) : IChatClient
    {
        private int _step;

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            if (_step >= calls.Length)
            {
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
            }

            var (tool, arguments) = calls[_step];
            var json = JsonSerializer.SerializeToElement(arguments);
            var args = json.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone());
            var call = new FunctionCallContent($"tool-{_step++}", tool, args);
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [call])));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
