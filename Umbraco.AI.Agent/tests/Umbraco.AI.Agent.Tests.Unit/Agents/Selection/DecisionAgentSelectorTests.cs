// DR-10 — Copilot auto mode routes with Decision
//
// Re-targeted at DecisionAgentSelector now that agent selection moved to the pluggable
// IAIAgentSelector chain (umbraco/Umbraco.AI#463) - this used to live inside AIAgentService as
// TrySelectAgentViaDecisionAsync. The Decision gate checks IAIProfileService.HasDefaultProfileAsync
// rather than catching an exception from GetDefaultProfileAsync, and the whole Decision attempt
// (gate + ask) falls back to "no opinion" (null) on any non-cancellation exception, so a site that
// doesn't use Decision at all (e.g. a database error resolving the default profile) never breaks
// agent routing - the next selector in the chain decides instead.
#pragma warning disable UMBRACOAI_DECISION
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents.Selection;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;

using Xunit;

using static Umbraco.AI.Agent.Tests.Unit.Agents.Selection.AgentSelectionTestBuilders;

using UmbracoAIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;
using UmbracoBuilderExtensions = Umbraco.AI.Agent.Core.Configuration.UmbracoBuilderExtensions;

namespace Umbraco.AI.Agent.Tests.Unit.Agents.Selection;

public class DecisionAgentSelectorTests
{
    private const string UserMessage = "Help me improve this page's SEO";

    private static readonly UmbracoAIAgent AgentA =
        CreateAgent(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"), "agent-a", description: "Handles topic A");
    private static readonly UmbracoAIAgent AgentB =
        CreateAgent(Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002"), "agent-b", description: "Handles topic B");
    private static readonly UmbracoAIAgent AgentC =
        CreateAgent(Guid.Parse("cccccccc-0000-0000-0000-000000000003"), "agent-c", description: "Handles topic C");

    // ---- Happy path --------------------------------------------------------------------------

    // AC - Decision picks a candidate
    public class GivenDecisionPicksCandidateB
    {
        private readonly AIAgentSelectionResult? _result;

        public GivenDecisionPicksCandidateB()
        {
            var (selector, decisionService, _, _, _) = CreateSelector();
            SetupDecisionAnswer(decisionService, AgentB.Id.ToString("D"));

            _result = selector.SelectAgentAsync(CreateRequest([AgentA, AgentB, AgentC])).GetAwaiter().GetResult();
        }

        [Fact]
        public void SelectsAgentB() => _result!.Agent.ShouldBe(AgentB);

        [Fact]
        public void RecordsTheDecisionSelectorId() => _result!.SelectorId.ShouldBe(AIAgentSelectorIds.Decision);
    }

    // AC - The Decision question describes the candidates, and state is the last user message
    public class GivenMultipleCandidates
    {
        private readonly ChoiceDecisionQuestion _sentQuestion;
        private readonly string? _sentState;

        public GivenMultipleCandidates()
        {
            var (selector, decisionService, _, _, _) = CreateSelector();
            ChoiceDecisionQuestion? capturedQuestion = null;
            string? capturedState = null;
            decisionService
                .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                .Callback<Action<AIDecisionBuilder>, DecisionRequest, CancellationToken>((_, r, _) =>
                {
                    capturedQuestion = (ChoiceDecisionQuestion)r.Questions[0];
                    capturedState = r.State?.GetString();
                })
                .ReturnsAsync(BuildAnswer(AgentA.Id.ToString("D")));

            var request = CreateRequest(
                [AgentA, AgentB, AgentC],
                messages: [new ChatMessage(ChatRole.User, UserMessage)]);

            selector.SelectAgentAsync(request).GetAwaiter().GetResult();

            _sentQuestion = capturedQuestion!;
            _sentState = capturedState;
        }

        [Fact]
        public void OptionKeysAreAgentIds()
            => _sentQuestion.Candidates.Select(o => o.Id).ShouldBe([AgentA.Id.ToString("D"), AgentB.Id.ToString("D"), AgentC.Id.ToString("D")]);

        [Fact]
        public void OptionDescriptionContainsAgentName() => DescriptionText(_sentQuestion.Candidates[1]).ShouldContain(AgentB.Name);

        [Fact]
        public void OptionDescriptionContainsAgentDescription() => DescriptionText(_sentQuestion.Candidates[1]).ShouldContain(AgentB.Description!);

        [Fact]
        public void StateIsTheLastUserMessage() => _sentState.ShouldBe(UserMessage);
    }

    // ---- Sad path / edge: defers (null) to the next selector in the chain --------------------

    // AC - Flag off
    public class GivenTheDecisionFlagIsOff
    {
        private readonly AIAgentSelectionResult? _result;
        private readonly Mock<IAIDecisionService> _decisionService;

        public GivenTheDecisionFlagIsOff()
        {
            var (selector, decisionService, _, _, _) = CreateSelector(flagEnabled: false);
            _decisionService = decisionService;
            _result = selector.SelectAgentAsync(CreateRequest([AgentA, AgentB, AgentC])).GetAwaiter().GetResult();
        }

        [Fact]
        public void HasNoOpinion() => _result.ShouldBeNull();

        [Fact]
        public void MakesNoDecisionCall() => VerifyNoDecisionCall(_decisionService);
    }

    // AC - No default Decision profile
    public class GivenNoDefaultDecisionProfile
    {
        private readonly AIAgentSelectionResult? _result;

        public GivenNoDefaultDecisionProfile()
        {
            var (selector, _, _, _, _) = CreateSelector(hasDefaultProfile: false);
            _result = selector.SelectAgentAsync(CreateRequest([AgentA, AgentB, AgentC])).GetAwaiter().GetResult();
        }

        [Fact]
        public void HasNoOpinion() => _result.ShouldBeNull();
    }

    // AC - The default-profile check itself throws (e.g. a database error)
    public class GivenTheDefaultProfileCheckThrows
    {
        private readonly AIAgentSelectionResult? _result;
        private readonly Mock<ILogger<DecisionAgentSelector>> _logger;

        public GivenTheDefaultProfileCheckThrows()
        {
            var (selector, _, profileService, _, logger) = CreateSelector();
            _logger = logger;
            profileService
                .Setup(x => x.HasDefaultProfileAsync(AICapability.Decision, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TimeoutException("Database timed out."));

            _result = selector.SelectAgentAsync(CreateRequest([AgentA, AgentB, AgentC])).GetAwaiter().GetResult();
        }

        [Fact]
        public void HasNoOpinion() => _result.ShouldBeNull();

        [Fact]
        public void LogsAWarning() => VerifyWarningLogged(_logger);
    }

    // AC - Decision itself throws
    public class GivenDecisionThrows
    {
        private readonly AIAgentSelectionResult? _result;
        private readonly Mock<ILogger<DecisionAgentSelector>> _logger;

        public GivenDecisionThrows()
        {
            var (selector, decisionService, _, _, logger) = CreateSelector();
            _logger = logger;
            decisionService
                .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("TypeSafe is down."));

            _result = selector.SelectAgentAsync(CreateRequest([AgentA, AgentB, AgentC])).GetAwaiter().GetResult();
        }

        [Fact]
        public void HasNoOpinion() => _result.ShouldBeNull();

        [Fact]
        public void LogsAWarning() => VerifyWarningLogged(_logger);
    }

    // AC - Decision answers with a key that isn't one of the candidates
    public class GivenDecisionReturnsAnUnknownKey
    {
        private readonly AIAgentSelectionResult? _result;

        public GivenDecisionReturnsAnUnknownKey()
        {
            var (selector, decisionService, _, _, _) = CreateSelector();
            SetupDecisionAnswer(decisionService, Guid.NewGuid().ToString("D"));

            _result = selector.SelectAgentAsync(CreateRequest([AgentA, AgentB, AgentC])).GetAwaiter().GetResult();
        }

        [Fact]
        public void HasNoOpinion() => _result.ShouldBeNull();
    }

    // AC - More than 255 candidates (ChoiceDecisionQuestion.Candidates only supports 2-255 entries)
    public class GivenMoreThanTwoHundredAndFiftyFiveCandidates
    {
        private readonly AIAgentSelectionResult? _result;
        private readonly Mock<IAIDecisionService> _decisionService;

        public GivenMoreThanTwoHundredAndFiftyFiveCandidates()
        {
            var (selector, decisionService, _, _, _) = CreateSelector();
            _decisionService = decisionService;
            _result = selector.SelectAgentAsync(CreateRequest(CreateManyAgents(256))).GetAwaiter().GetResult();
        }

        [Fact]
        public void HasNoOpinion() => _result.ShouldBeNull();

        [Fact]
        public void MakesNoDecisionCall() => VerifyNoDecisionCall(_decisionService);
    }

    // ---- Sad path: cancellation is never treated as "no opinion" ----------------------------

    public class GivenTheDefaultProfileCheckThrowsCancellation
    {
        private readonly DecisionAgentSelector _selector;

        public GivenTheDefaultProfileCheckThrowsCancellation()
        {
            var (selector, _, profileService, _, _) = CreateSelector();
            _selector = selector;
            profileService
                .Setup(x => x.HasDefaultProfileAsync(AICapability.Decision, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new OperationCanceledException());
        }

        [Fact]
        public async Task Propagates()
            => await Should.ThrowAsync<OperationCanceledException>(
                () => _selector.SelectAgentAsync(CreateRequest([AgentA, AgentB, AgentC])));
    }

    public class GivenDecisionThrowsCancellation
    {
        private readonly DecisionAgentSelector _selector;

        public GivenDecisionThrowsCancellation()
        {
            var (selector, decisionService, _, _, _) = CreateSelector();
            _selector = selector;
            decisionService
                .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new OperationCanceledException());
        }

        [Fact]
        public async Task Propagates()
            => await Should.ThrowAsync<OperationCanceledException>(
                () => _selector.SelectAgentAsync(CreateRequest([AgentA, AgentB, AgentC])));
    }

    // ---- Through the real selection service: default chain order ----------------------------

    // AC - Decision answers: it picks the agent, LLM is never asked
    public class GivenDecisionAnswersInTheDefaultChain
    {
        private readonly AIAgentSelectionResult? _result;
        private readonly List<IList<ChatMessage>> _llmPrompts;

        public GivenDecisionAnswersInTheDefaultChain()
        {
            var (decisionSelector, decisionService, _, _, _) = CreateSelector();
            SetupDecisionAnswer(decisionService, AgentB.Id.ToString("D"));
            var (llmSelector, llmPrompts) = CreateLLMSelector(AgentA.Id.ToString("D"));
            _llmPrompts = llmPrompts;

            var service = new SelectionServiceBuilder()
                .WithAgents(AgentA, AgentB)
                .WithSelectors(decisionSelector, llmSelector)
                .Build();

            _result = service.SelectAgentAsync(CreateInput()).GetAwaiter().GetResult();
        }

        [Fact]
        public void PicksTheAgentDecisionAnswered() => _result!.Agent.ShouldBe(AgentB);

        [Fact]
        public void RecordsTheDecisionSelectorId() => _result!.SelectorId.ShouldBe(AIAgentSelectorIds.Decision);

        [Fact]
        public void LLMIsNeverAsked() => _llmPrompts.ShouldBeEmpty();
    }

    // AC - Decision defers (no opinion): LLM picks the agent instead
    public class GivenDecisionDefersInTheDefaultChain
    {
        private readonly AIAgentSelectionResult? _result;

        public GivenDecisionDefersInTheDefaultChain()
        {
            var (decisionSelector, _, _, _, _) = CreateSelector(flagEnabled: false);
            var (llmSelector, _) = CreateLLMSelector(AgentB.Id.ToString("D"));

            var service = new SelectionServiceBuilder()
                .WithAgents(AgentA, AgentB)
                .WithSelectors(decisionSelector, llmSelector)
                .Build();

            _result = service.SelectAgentAsync(CreateInput()).GetAwaiter().GetResult();
        }

        [Fact]
        public void PicksTheAgentLLMAnswered() => _result!.Agent.ShouldBe(AgentB);

        [Fact]
        public void RecordsTheLlmSelectorId() => _result!.SelectorId.ShouldBe(AIAgentSelectorIds.Llm);
    }

    // ---- The real default registration (not a copy of it) ------------------------------------

    // AC - Default order is Decision, then LLM
    public class GivenTheDefaultAIAgentSelectorRegistration
    {
        private readonly AIAgentSelectorCollection _collection;

        public GivenTheDefaultAIAgentSelectorRegistration()
        {
            var builder = new AIAgentSelectorCollectionBuilder();
            UmbracoBuilderExtensions.AddDefaultAIAgentSelectors(builder);

            _collection = BuildCollection(builder);
        }

        [Fact]
        public void OrderIsDecisionThenLlm()
            => _collection.Select(s => s.GetType()).ShouldBe([typeof(DecisionAgentSelector), typeof(LLMAgentSelector)]);
    }

    // AC - Insert<StickyAgentSelector>() runs it ahead of the default registration
    public class GivenStickyInsertedAheadOfTheDefaultRegistration
    {
        private readonly AIAgentSelectorCollection _collection;

        public GivenStickyInsertedAheadOfTheDefaultRegistration()
        {
            var builder = new AIAgentSelectorCollectionBuilder();
            UmbracoBuilderExtensions.AddDefaultAIAgentSelectors(builder);
            builder.Insert<StickyAgentSelector>();

            _collection = BuildCollection(builder);
        }

        [Fact]
        public void OrderIsStickyThenDecisionThenLlm()
            => _collection.Select(s => s.GetType()).ShouldBe([typeof(StickyAgentSelector), typeof(DecisionAgentSelector), typeof(LLMAgentSelector)]);
    }

    /// <summary>
    /// Resolves <paramref name="builder"/>'s collection through a real <see cref="IServiceProvider"/>
    /// (the builder's own <c>RegisterWith</c>), with every default selector's dependencies mocked -
    /// matches <c>AgentSelectionRegistrationTests</c>' approach for exercising the real registration
    /// instead of a copy of it.
    /// </summary>
    private static AIAgentSelectorCollection BuildCollection(AIAgentSelectorCollectionBuilder builder)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Mock.Of<IAIDecisionService>());
        services.AddSingleton(Mock.Of<IAIProfileService>());
        services.AddSingleton(Mock.Of<IAIExperimentalFeatures>());
        services.AddSingleton(Mock.Of<ILogger<DecisionAgentSelector>>());
        services.AddSingleton(Mock.Of<IAIChatClientFactory>());
        builder.RegisterWith(services);

        return services.BuildServiceProvider().GetRequiredService<AIAgentSelectorCollection>();
    }

    // ---- Shared helpers -----------------------------------------------------------------------

    private static string DescriptionText(DecisionCandidate candidate)
        => string.Concat(candidate.Description!.OfType<TextContent>().Select(t => t.Text));

    private static (
        DecisionAgentSelector Selector,
        Mock<IAIDecisionService> DecisionService,
        Mock<IAIProfileService> ProfileService,
        Mock<IAIExperimentalFeatures> ExperimentalFeatures,
        Mock<ILogger<DecisionAgentSelector>> Logger) CreateSelector(bool flagEnabled = true, bool hasDefaultProfile = true)
    {
        var decisionService = new Mock<IAIDecisionService>();
        var profileService = new Mock<IAIProfileService>();
        var experimentalFeatures = new Mock<IAIExperimentalFeatures>();
        var logger = new Mock<ILogger<DecisionAgentSelector>>();

        experimentalFeatures.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(flagEnabled);
        profileService
            .Setup(x => x.HasDefaultProfileAsync(AICapability.Decision, It.IsAny<CancellationToken>()))
            .ReturnsAsync(hasDefaultProfile);

        var selector = new DecisionAgentSelector(decisionService.Object, profileService.Object, experimentalFeatures.Object, logger.Object);
        return (selector, decisionService, profileService, experimentalFeatures, logger);
    }

    private static void SetupDecisionAnswer(Mock<IAIDecisionService> decisionService, string key)
        => decisionService
            .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildAnswer(key));

    private static DecisionResponse BuildAnswer(string key) => new(
    [
        new ChoiceDecisionAnswer("agent", key, [new DecisionProbability(key, 0.9)]),
    ]);

    private static void VerifyNoDecisionCall(Mock<IAIDecisionService> decisionService)
        => decisionService.Verify(
            s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);

    private static void VerifyWarningLogged(Mock<ILogger<DecisionAgentSelector>> logger)
        => logger.Verify(
            l => l.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);

    private static List<UmbracoAIAgent> CreateManyAgents(int count)
    {
        var agents = new List<UmbracoAIAgent>();
        for (var i = 0; i < count; i++)
        {
            agents.Add(CreateAgent(Guid.NewGuid(), $"many-agent-{i}"));
        }

        return agents;
    }
}
