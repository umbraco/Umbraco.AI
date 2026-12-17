// DR-9 — Branch automations on a decision
using System.Reflection;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Umbraco.AI.Automate.Actions;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Core.Settings;
using static Umbraco.AI.Automate.Tests.Unit.Actions.DecisionServiceSetup;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Security;
using Umbraco.Automate.Core.Settings;
using Umbraco.Cms.Core.Services;
using Xunit;

#pragma warning disable UMBRACOAI_DECISION
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Automate.Tests.Unit.Actions;

public class DecisionActionsTests
{
    private readonly Mock<IAIDecisionService> _decisionServiceMock = new();
    private readonly Mock<IAIExperimentalFeatures> _experimentalMock = new();
    private readonly ActionInfrastructure _infrastructure = new(new Mock<IEditableModelResolver>().Object);

    public DecisionActionsTests()
    {
        _experimentalMock.Setup(x => x.IsCapabilityEnabled(It.IsAny<Umbraco.AI.Core.Models.AICapability>())).Returns(true);
    }

    #region Scenario: "Ask yes/no" and the provider answers true-probability 0.9

    [Fact]
    public async Task AskYesNo_Succeeds()
    {
        SetupBinary(0.9);

        var result = await CreateYesNo().ExecuteAsync(YesNoContext(), CancellationToken.None);

        result.Status.ShouldBe(ActionResultStatus.Success);
    }

    [Fact]
    public async Task AskYesNo_OutputsAnswerTrue()
    {
        SetupBinary(0.9);

        var result = await CreateYesNo().ExecuteAsync(YesNoContext(), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskYesNoDecisionOutput>().Answer.ShouldBeTrue();
    }

    [Fact]
    public async Task AskYesNo_OutputsProbability()
    {
        SetupBinary(0.9);

        var result = await CreateYesNo().ExecuteAsync(YesNoContext(), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskYesNoDecisionOutput>().Probability.ShouldBe(0.9);
    }

    #endregion

    #region Scenario: "Ask pick-one" with options a, b and the provider picks b

    [Fact]
    public async Task AskChoice_OutputsChosenKey()
    {
        _decisionServiceMock.Answers(q => Choice(q.Id, "b", 0.8));
        var action = new AskChoiceDecisionAction(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskChoiceDecisionAction>>());

        var result = await action.ExecuteAsync(Context(UmbracoAIAutomateConstants.ActionTypes.AskChoiceDecision,
            new AskChoiceDecisionSettings { Instructions = "Pick", Options = [new AskChoiceDecisionOption { Key = "a" }, new AskChoiceDecisionOption { Key = "b" }] }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskChoiceDecisionOutput>().Choice.ShouldBe("b");
    }

    #endregion

    #region Sad path: "Ask pick-one" provider rejects the request as invalid

    [Fact]
    public async Task AskChoice_WhenProviderRejectsTheRequest_ReportsANonRetryableConfigurationError()
    {
        // StepErrorCategoryMapping (from #557) is what makes this non-retryable instead of Unknown --
        // resending the same request to the same model can never change the answer.
        _decisionServiceMock.Throws(new AIProviderException(
            new AIProviderErrorInfo(AIProviderErrorCategory.InvalidRequest, "unknown model", ProviderCode: null, "unknown model")));
        var action = new AskChoiceDecisionAction(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskChoiceDecisionAction>>());

        var result = await action.ExecuteAsync(Context(UmbracoAIAutomateConstants.ActionTypes.AskChoiceDecision,
            new AskChoiceDecisionSettings { Instructions = "Pick", Options = [new AskChoiceDecisionOption { Key = "a" }, new AskChoiceDecisionOption { Key = "b" }] }), CancellationToken.None);

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.ConfigurationError);
    }

    #endregion

    #region Scenario: "Ask score" with levels low, high and the provider returns 1.0

    [Fact]
    public async Task AskScore_OutputsLevel()
    {
        _decisionServiceMock.Answers(q => Score(q.Id, 1.0, 0.7));
        var action = new AskScoreDecisionAction(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskScoreDecisionAction>>());

        var result = await action.ExecuteAsync(Context(UmbracoAIAutomateConstants.ActionTypes.AskScoreDecision,
            new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["low", "high"] }), CancellationToken.None);

        result.OutputData.ShouldBeOfType<AskScoreDecisionOutput>().Level.ShouldBe("high");
    }

    #endregion

    #region Sad path: "Ask score" provider rejects the request as invalid

    [Fact]
    public async Task AskScore_WhenProviderRejectsTheRequest_ReportsANonRetryableConfigurationError()
    {
        // StepErrorCategoryMapping (from #557) is what makes this non-retryable instead of Unknown --
        // resending the same request to the same model can never change the answer.
        _decisionServiceMock.Throws(new AIProviderException(
            new AIProviderErrorInfo(AIProviderErrorCategory.InvalidRequest, "unknown model", ProviderCode: null, "unknown model")));
        var action = new AskScoreDecisionAction(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskScoreDecisionAction>>());

        var result = await action.ExecuteAsync(Context(UmbracoAIAutomateConstants.ActionTypes.AskScoreDecision,
            new AskScoreDecisionSettings { Instructions = "Rate", Levels = ["low", "high"] }), CancellationToken.None);

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.ConfigurationError);
    }

    #endregion

    #region Scenario: ProfileId is empty

    [Fact]
    public async Task AskYesNo_WithoutProfileId_DoesNotSetProfileOnBuilder()
    {
        var sent = new List<(Action<AIDecisionBuilder> Configure, DecisionRequest Request)>();
        _decisionServiceMock.Records(sent, r => new DecisionResponse([Binary(r.Questions[0].Id, 0.9)]));

        await CreateYesNo().ExecuteAsync(YesNoContext(), CancellationToken.None);

        var builder = new AIDecisionBuilder();
        sent[0].Configure(builder);
        // ProfileId is internal to Umbraco.AI.Core (not visible to this assembly), so read the
        // backing field via reflection, mirroring TranscribeAudioActionTests' GetPrivateField.
        GetPrivateField<Guid?>(builder, "_profileId").ShouldBeNull(); // null = default Decision profile
    }

    #endregion

    #region Scenario: Instructions come from a bound value

    [Fact]
    public async Task AskYesNo_SendsResolvedInstructions()
    {
        var sent = new List<(Action<AIDecisionBuilder> Configure, DecisionRequest Request)>();
        _decisionServiceMock.Records(sent, r => new DecisionResponse([Binary(r.Questions[0].Id, 0.9)]));

        await CreateYesNo().ExecuteAsync(YesNoContext(instructions: "value from earlier step"), CancellationToken.None);

        TextOf(((BinaryDecisionQuestion)sent[0].Request.Questions[0]).Instructions).ShouldBe("value from earlier step");
    }

    #endregion

    #region Scenario: True/false criteria can be bound to an upstream action's output

    [Fact]
    public void TrueCriteria_SupportsBindings()
    {
        var field = GetField<AskYesNoDecisionSettings>(nameof(AskYesNoDecisionSettings.TrueCriteria));

        field.SupportsBindings.ShouldBeTrue();
    }

    [Fact]
    public void FalseCriteria_SupportsBindings()
    {
        var field = GetField<AskYesNoDecisionSettings>(nameof(AskYesNoDecisionSettings.FalseCriteria));

        field.SupportsBindings.ShouldBeTrue();
    }

    private static FieldAttribute GetField<TSettings>(string propertyName)
    {
        var property = typeof(TSettings).GetProperty(propertyName);
        property.ShouldNotBeNull($"Expected property '{propertyName}' on {typeof(TSettings).Name}.");
        var attribute = property.GetCustomAttribute<FieldAttribute>();
        attribute.ShouldNotBeNull($"Expected [Field] attribute on {typeof(TSettings).Name}.{propertyName}.");
        return attribute;
    }

    #endregion

    #region Sad path: flag turned off after startup

    [Fact]
    public async Task AskYesNo_WhenFlagOff_FailsWithValidation()
    {
        _experimentalMock.Setup(x => x.IsCapabilityEnabled(It.IsAny<Umbraco.AI.Core.Models.AICapability>())).Returns(false);

        var result = await CreateYesNo().ExecuteAsync(YesNoContext(), CancellationToken.None);

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);
    }

    [Fact]
    public async Task AskYesNo_WhenFlagOff_DoesNotCallProvider()
    {
        _experimentalMock.Setup(x => x.IsCapabilityEnabled(It.IsAny<Umbraco.AI.Core.Models.AICapability>())).Returns(false);

        await CreateYesNo().ExecuteAsync(YesNoContext(), CancellationToken.None);

        _decisionServiceMock.VerifyNeverCalled();
    }

    #endregion

    #region Sad path: "Ask pick-one" with 1 option (rejected by Core's Decision validator)

    [Fact]
    public async Task AskChoice_WithOneOption_FailsWithValidation()
    {
        // Core's ValidatingDecisionClient (via the shared DecisionQuestionValidator) is the single
        // source of the 2..255 option-count rule, and throws ArgumentException before any provider
        // call — the action just maps that to Validation, same as it does for any other
        // structurally invalid question Core rejects.
        _decisionServiceMock.Throws(new ArgumentException("Options must contain between 2 and 255 entries.", "question"));
        var action = new AskChoiceDecisionAction(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskChoiceDecisionAction>>());

        var result = await action.ExecuteAsync(Context(UmbracoAIAutomateConstants.ActionTypes.AskChoiceDecision,
            new AskChoiceDecisionSettings { Instructions = "Pick", Options = [new AskChoiceDecisionOption { Key = "a" }] }), CancellationToken.None);

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);
    }

    #endregion

    #region Scenario: the Options key/value list maps to candidates

    [Fact]
    public async Task AskChoice_MapsKeyAndValue_ToIdAndDescription()
    {
        var sent = await CaptureChoiceQuestionAsync(new AskChoiceDecisionOption { Key = "a", Value = "Apple" }, new AskChoiceDecisionOption { Key = "b" });

        (sent!.Candidates[0].Id, TextOf(sent.Candidates[0].Description)).ShouldBe(("a", "Apple"));
    }

    [Fact]
    public async Task AskChoice_MapsBlankValue_ToTheKeyAsDescription()
    {
        var sent = await CaptureChoiceQuestionAsync(new AskChoiceDecisionOption { Key = "a", Value = "  " }, new AskChoiceDecisionOption { Key = "b" });

        TextOf(sent!.Candidates[0].Description).ShouldBe("a");
    }

    [Fact]
    public async Task AskChoice_MapsNullValue_ToTheKeyAsDescription()
    {
        var sent = await CaptureChoiceQuestionAsync(new AskChoiceDecisionOption { Key = "a", Value = null }, new AskChoiceDecisionOption { Key = "b" });

        TextOf(sent!.Candidates[0].Description).ShouldBe("a");
    }

    [Fact]
    public async Task AskChoice_TrimsSurroundingWhitespace_FromKey()
    {
        var sent = await CaptureChoiceQuestionAsync(new AskChoiceDecisionOption { Key = "  a  ", Value = "Apple" }, new AskChoiceDecisionOption { Key = "b" });

        sent!.Candidates[0].Id.ShouldBe("a");
    }

    [Fact]
    public async Task AskChoice_TrimsSurroundingWhitespace_FromValue()
    {
        var sent = await CaptureChoiceQuestionAsync(new AskChoiceDecisionOption { Key = "a", Value = "  Apple  " }, new AskChoiceDecisionOption { Key = "b" });

        TextOf(sent!.Candidates[0].Description).ShouldBe("Apple");
    }

    [Fact]
    public async Task AskChoice_PreservesOrder()
    {
        var sent = await CaptureChoiceQuestionAsync(
            new AskChoiceDecisionOption { Key = "b" },
            new AskChoiceDecisionOption { Key = "a" });

        sent!.Candidates.Select(c => c.Id).ShouldBe(["b", "a"]);
    }

    [Fact]
    public async Task AskChoice_WithAnEmptyKey_FailsWithValidation()
    {
        // M.E.AI rejects an empty candidate id; the action reports it as a validation error.
        var result = await RunChoiceAsync(new AskChoiceDecisionOption { Key = "", Value = "desc" }, new AskChoiceDecisionOption { Key = "b" });

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);
    }

    [Fact]
    public async Task AskChoice_WithANullOptionEntry_FailsWithValidation()
    {
        // A null entry (e.g. hand-edited settings JSON) must not throw a NullReferenceException.
        var result = await RunChoiceAsync(null!, new AskChoiceDecisionOption { Key = "b" });

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);
    }

    [Fact]
    public async Task AskChoice_WithANullKey_FailsWithValidation()
    {
        // A "key": null entry deserializes AskChoiceDecisionOption.Key to null despite its
        // string.Empty default, so this must not throw either.
        var result = await RunChoiceAsync(new AskChoiceDecisionOption { Key = null!, Value = "desc" }, new AskChoiceDecisionOption { Key = "b" });

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Validation);
    }

    [Fact]
    public async Task AskChoice_WithADuplicateKey_DoesNotCallTheProvider()
    {
        await RunChoiceAsync(new AskChoiceDecisionOption { Key = "a" }, new AskChoiceDecisionOption { Key = "a" });

        _decisionServiceMock.VerifyNeverCalled();
    }

    private Task<ActionResult> RunChoiceAsync(params AskChoiceDecisionOption[] options)
    {
        _decisionServiceMock.Answers(q => Choice(q.Id, "a", 0.5));
        var action = new AskChoiceDecisionAction(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskChoiceDecisionAction>>());

        return action.ExecuteAsync(Context(UmbracoAIAutomateConstants.ActionTypes.AskChoiceDecision,
            new AskChoiceDecisionSettings { Instructions = "Pick", Options = [.. options] }), CancellationToken.None);
    }

    private async Task<ChoiceDecisionQuestion?> CaptureChoiceQuestionAsync(params AskChoiceDecisionOption[] options)
    {
        var sent = new List<(Action<AIDecisionBuilder> Configure, DecisionRequest Request)>();
        _decisionServiceMock.Records(sent, r => new DecisionResponse([Choice(r.Questions[0].Id, "a", 0.5)]));
        var action = new AskChoiceDecisionAction(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskChoiceDecisionAction>>());

        await action.ExecuteAsync(Context(UmbracoAIAutomateConstants.ActionTypes.AskChoiceDecision,
            new AskChoiceDecisionSettings { Instructions = "Pick", Options = [.. options] }), CancellationToken.None);

        return sent.Count == 0 ? null : (ChoiceDecisionQuestion)sent[0].Request.Questions[0];
    }

    #endregion

    #region Sad path: provider throws

    [Fact]
    public async Task AskYesNo_WhenProviderThrows_FailsWithUnknown()
    {
        SetupBinaryThrows("Jev is down");

        var result = await CreateYesNo().ExecuteAsync(YesNoContext(), CancellationToken.None);

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Unknown);
    }

    [Fact]
    public async Task AskYesNo_WhenProviderThrows_SurfacesProviderMessage()
    {
        SetupBinaryThrows("Jev is down");

        var result = await CreateYesNo().ExecuteAsync(YesNoContext(), CancellationToken.None);

        result.Exception!.Message.ShouldContain("Jev is down"); // ActionResult exposes Exception, not ErrorMessage
    }

    [Fact]
    public async Task AskYesNo_WhenProviderRejectsTheApiKey_ReportsANonRetryableAuthenticationError()
    {
        // StepErrorCategoryMapping (from #557) is what makes this non-retryable instead of Unknown --
        // resending the same request to the same rejected key can never succeed.
        _decisionServiceMock.Throws(new AIProviderException(
            new AIProviderErrorInfo(AIProviderErrorCategory.Authentication, "invalid api key", ProviderCode: null, "invalid api key")));

        var result = await CreateYesNo().ExecuteAsync(YesNoContext(), CancellationToken.None);

        result.ErrorCategory.ShouldBe(StepRunErrorCategory.Authentication);
    }

    #endregion

    private void SetupBinary(double trueProbability)
        => _decisionServiceMock.Answers(q => Binary(q.Id, trueProbability));

    private void SetupBinaryThrows(string message)
        // AIProviderException (not InvalidOperationException, which the action maps to
        // Validation for "no default profile") is what a real provider failure surfaces as.
        => _decisionServiceMock.Throws(new AIProviderException(new AIProviderErrorInfo(AIProviderErrorCategory.Unknown, message, null, message)));

    private AskYesNoDecisionAction CreateYesNo()
        => new(_infrastructure, _decisionServiceMock.Object, _experimentalMock.Object, Mock.Of<IMediaService>(), Mock.Of<IAIUmbracoMediaResolver>(), Mock.Of<IAutomationActionAuthorizer>(), Mock.Of<ILogger<AskYesNoDecisionAction>>());

    private static ActionContext YesNoContext(string instructions = "Is this spam?")
        => Context(UmbracoAIAutomateConstants.ActionTypes.AskYesNoDecision, new AskYesNoDecisionSettings { Instructions = instructions });

    private static ActionContext Context(string alias, object settings)
        => new()
        {
            AutomationId = Guid.NewGuid(),
            RunId = Guid.NewGuid(),
            StepId = Guid.NewGuid(),
            ActionAlias = alias,
            Settings = settings,
        };

    private static T? GetPrivateField<T>(object instance, string fieldName)
    {
        var field = instance.GetType()
            .GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        field.ShouldNotBeNull($"Expected private field '{fieldName}' on {instance.GetType().Name}.");
        return (T?)field.GetValue(instance);
    }
}
