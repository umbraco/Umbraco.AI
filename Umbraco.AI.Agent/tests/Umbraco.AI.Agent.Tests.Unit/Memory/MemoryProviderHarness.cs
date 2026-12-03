using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Moq;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Settings;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

using AgentConstants = Umbraco.AI.Agent.Core.Constants;
using CoreConstants = Umbraco.AI.Core.Constants;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

/// <summary>
/// A space type for a shared chat or project: claimed when the run's context carries <see cref="SpaceKeyProperty"/>.
/// </summary>
internal sealed class ClaimingSharedSpaceResolver : IAIMemorySpaceResolver
{
    public const string SpaceType = "shared-chat";
    public const string SpaceKeyProperty = "Test.SharedSpaceKey";

    public IReadOnlyCollection<string> SpaceTypes { get; } = [SpaceType];

    public Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
        => Task.FromResult<AIMemorySpace?>(context.RuntimeContext.TryGetValue<Guid>(SpaceKeyProperty, out var key)
            ? new AIMemorySpace(SpaceType, key)
            : null);

    public Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
}

/// <summary>
/// What one turn of the agent sent to the model, as far as memory is concerned.
/// </summary>
internal sealed record MemoryTurn(
    string? Block,
    string? PendingSystemMessage,
    IReadOnlyList<string> ToolNames,
    JsonElement Session,
    IReadOnlyList<AIContextResolverResource> Resources)
{
    public string SerializedSession => Session.GetRawText();
}

/// <summary>
/// The real <see cref="AIMemoryContextProvider"/> attached to a real <see cref="ChatClientAgent"/> the way
/// <c>AIAgentFactory</c> attaches it (a new agent per request, the session restored from the saved one), over the real
/// memory service, effective-memory resolver, tools and a fake repository. The model is a fake that records what it was sent.
/// </summary>
internal sealed class MemoryProviderHarness
{
    private readonly Mock<IAIRuntimeContextAccessor> _accessor = new();
    private readonly Mock<IBackOfficeSecurityAccessor> _backOffice = new();
    private readonly Mock<IAIMemoryUserPreference> _preference = new();
    private readonly Mock<IAISettingsService> _settings = new();
    private readonly AIMemorySpaceResolverCollection _resolvers;

    public MemoryProviderHarness(AIAgentMemoryMode mode = AIAgentMemoryMode.WorkAndPerson)
        : this(new MemoryServiceHarness(new ClaimingSharedSpaceResolver()), mode: mode)
    {
    }

    /// <param name="memory">The stored memories, which a second harness (another agent or user) can share.</param>
    /// <param name="agentId">The agent, when it isn't the memory harness's.</param>
    /// <param name="userKey">The signed-in user, when it isn't the memory harness's.</param>
    /// <param name="mode">The agent's memory mode.</param>
    public MemoryProviderHarness(
        MemoryServiceHarness memory,
        Guid? agentId = null,
        Guid? userKey = null,
        AIAgentMemoryMode mode = AIAgentMemoryMode.WorkAndPerson)
    {
        Mode = mode;
        Memory = memory;
        AgentId = agentId ?? memory.AgentId;
        UserKey = userKey ?? memory.UserKey;
        _resolvers = new AIMemorySpaceResolverCollection(() => [new ClaimingSharedSpaceResolver(), new UserAgentMemorySpaceResolver()]);

        _settings.Setup(s => s.GetSettingValueAsync<bool>(AIMemorySettings.EnabledKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => SiteEnabled);
        _settings.Setup(s => s.GetSettingValueAsync<AIPersonalMemoryPolicy>(AIMemorySettings.PersonalMemoryKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => Policy);
        _preference.Setup(p => p.GetAboutYouEnabledAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => PersonalPreference);

        var user = new Mock<IUser>();
        user.SetupGet(u => u.Key).Returns(UserKey);
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(s => s.CurrentUser).Returns(user.Object);
        _backOffice.SetupGet(b => b.BackOfficeSecurity).Returns(() => SignedIn ? security.Object : null);

        Entity.Setup(e => e.FormatForLlm(It.IsAny<AISerializedEntity>())).Returns("entity");
        Entity.Setup(e => e.FormatElementForLlm(It.IsAny<AISerializedEntity>())).Returns("element");
    }

    public MemoryServiceHarness Memory { get; }

    public Guid AgentId { get; }

    public Guid UserKey { get; }

    public Mock<IAIEntityContextHelper> Entity { get; } = new();

    public AIAgentMemoryMode Mode { get; set; }

    public bool SiteEnabled { get; set; } = true;

    public AIPersonalMemoryPolicy Policy { get; set; } = AIPersonalMemoryPolicy.Allowed;

    /// <summary>
    /// The user's own switch, or <c>null</c> when they never touched it.
    /// </summary>
    public bool? PersonalPreference { get; set; }

    public bool SignedIn { get; set; } = true;

    /// <summary>
    /// Changes the restored session before the turn runs, to put state in it that the provider didn't write.
    /// </summary>
    public Action<AgentSession>? TamperSession { get; set; }

    /// <summary>
    /// Runs one turn on a new agent, as the factory builds one for each request.
    /// </summary>
    /// <param name="savedSession">The session saved after the previous turn, or <c>null</c> for a run that keeps none.</param>
    /// <param name="configure">Sets properties on the run's runtime context.</param>
    /// <param name="calls">Tool calls the model makes in this turn, one after the other.</param>
    public async Task<MemoryTurn> RunTurnAsync(
        JsonElement? savedSession = null,
        Action<AIRuntimeContext>? configure = null,
        params (string Tool, object Arguments)[] calls)
    {
        var runtimeContext = new AIRuntimeContext([]);
        configure?.Invoke(runtimeContext);
        _accessor.SetupGet(a => a.Context).Returns(runtimeContext);

        var provider = new AIMemoryContextProvider(
            AgentId,
            Mode,
            Memory.Service,
            _resolvers,
            new AIEffectiveMemoryResolver(_settings.Object, _preference.Object),
            new AIMemorySaveCheckCollection(() => [new AIMemoryRulesCheck()]),
            _accessor.Object,
            Entity.Object,
            _backOffice.Object);

        var model = new RecordingModel(calls);
        var agent = new ChatClientAgent(model, new ChatClientAgentOptions
        {
            ChatOptions = new ChatOptions { Instructions = "You are a helpful agent." },
            AIContextProviders = [provider]
        });

        var session = savedSession is { } saved
            ? await agent.DeserializeSessionAsync(saved)
            : await agent.CreateSessionAsync();

        TamperSession?.Invoke(session);
        await agent.RunAsync("hello", session);

        var resources = runtimeContext.GetValue<IReadOnlyList<AIContextResolverResource>>(CoreConstants.ContextKeys.AdditionalResources) ?? [];
        var block = resources.FirstOrDefault(r => r.Id == AIMemoryPrompt.BlockResourceId)?.Settings as TextResourceSettings;

        return new MemoryTurn(
            block?.Content,
            runtimeContext.GetValue<string>(AgentConstants.ContextKeys.PendingSystemMessage),
            model.ToolNames,
            await agent.SerializeSessionAsync(session),
            resources);
    }

    private sealed class RecordingModel((string Tool, object Arguments)[] calls) : IChatClient
    {
        private int _step;

        public IReadOnlyList<string> ToolNames { get; private set; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            if (_step == 0)
            {
                ToolNames = (options?.Tools ?? []).Select(t => t.Name).ToList();
            }

            if (_step >= calls.Length)
            {
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
            }

            var (tool, arguments) = calls[_step];
            var json = JsonSerializer.SerializeToElement(arguments);
            var args = json.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone());
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent($"call-{_step++}", tool, args)])));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
