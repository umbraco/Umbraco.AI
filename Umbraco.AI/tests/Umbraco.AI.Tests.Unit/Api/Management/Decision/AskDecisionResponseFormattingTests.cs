// DR-4 — Ask decisions over the Management API: real MVC *output* formatting for POST decision/ask.
//
// AskDecisionControllerTests exercises the controller directly and asserts against the returned
// IActionResult's .Value (a strongly-typed DecisionResponseModel), so it can't see whether the
// serialized HTTP *response body* actually carries the `$type` discriminator the endpoint promises. Its
// SerializesWithTheBinaryDiscriminator test gets close, but calls JsonSerializer.Serialize<DecisionResponseModel>
// directly against the already-cast base type — that's exactly the polymorphic contract ASP.NET Core's
// own output formatter does NOT get for free from an OkObjectResult, because OkObjectResult's constructor
// takes `object? value` and erases the compile-time DecisionResponseModel type. A regression here (e.g.
// reverting to plain `Ok(mapped)`) would still pass that test while breaking real HTTP traffic.
//
// This test instead runs the actual AskDecisionController.Ask(...) result through ASP.NET Core's real
// output-formatter pipeline — the same NamedSystemTextJsonOutputFormatter wiring
// UmbracoAIUmbracoBuilderExtensions.AddJsonOptions registers via [JsonOptionsName], as
// AskDecisionRequestFormattingTests already does for the *input* side. The controller instance is real;
// only its service dependencies are mocked, exactly as AskDecisionControllerTests does.
#pragma warning disable UMBRACOAI_DECISION // Tests the experimental Decision controller
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Api.Common.DependencyInjection;
using Umbraco.Cms.Api.Common.Filters;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Web.Api.Management.Decision.Controllers;
using Umbraco.AI.Web.Api.Management.Decision.Models;

namespace Umbraco.AI.Tests.Unit.Api.Management.Decision;

public class AskDecisionResponseFormattingTests : IAsyncLifetime
{
    private WebApplication? _app;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AskDecisionResponseFormattingTests).Assembly)
            .AddJsonOptions(Umbraco.AI.Web.Constants.ManagementApi.ApiName, options =>
            {
                // Mirror the naming policies UmbracoAIUmbracoBuilderExtensions.AddJsonOptions applies to the
                // Management API, so key casing is asserted against what real traffic gets.
                options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
            });

        _app = builder.Build();
        _app.MapControllers();
        await _app.StartAsync();
    }

    public async Task DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync();
        }
    }

    private async Task<string> GetJsonAsync(string route)
    {
        var response = await _app!.GetTestClient().GetAsync(route);
        return await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task BinaryResponse_IncludesTheBinaryDiscriminator()
        => (await GetJsonAsync("/decision-response-formatting-test/binary")).ShouldContain("\"$type\":\"binary\"");

    [Fact]
    public async Task ChoiceResponse_IncludesTheChoiceDiscriminator()
        => (await GetJsonAsync("/decision-response-formatting-test/choice")).ShouldContain("\"$type\":\"choice\"");

    [Fact]
    public async Task ScoreResponse_IncludesTheScoreDiscriminator()
        => (await GetJsonAsync("/decision-response-formatting-test/score")).ShouldContain("\"$type\":\"score\"");

    [Fact]
    public async Task UnansweredResponse_IncludesTheUnansweredDiscriminator()
        => (await GetJsonAsync("/decision-response-formatting-test/unanswered")).ShouldContain("\"$type\":\"unanswered\"");

    // Candidate ids are opaque and compared exactly, so the probabilities must come back keyed by the
    // same ids the caller sent, not run through the API's camelCase dictionary key policy.
    [Fact]
    public async Task ChoiceResponse_KeepsCandidateIdCasingInProbabilities()
    {
        var json = await GetJsonAsync("/decision-response-formatting-test/choice-mixed-case");

        // Shouldly's string ShouldContain ignores case by default, which would hide exactly this bug.
        json.ShouldContain("\"selectedCandidateId\":\"Billing\"", Case.Sensitive);
        json.ShouldContain("\"Billing\":0.91", Case.Sensitive);
        json.ShouldContain("\"SALES\":0.09", Case.Sensitive);
    }
}

// Mirrors AskDecisionController's [JsonOptionsName]-tagged shape (see AskDecisionRequestFormattingTests'
// DecisionFormattingTestController) without its auth/versioning/capability-gate concerns, which are
// covered separately by AskDecisionControllerTests and AICapabilityGateFilterTests. Each action
// drives the real AskDecisionController.Ask(...) with a mocked IAIDecisionService and returns the exact
// IActionResult it produces, so the assertions above exercise production response construction.
[ApiController]
[JsonOptionsName(Umbraco.AI.Web.Constants.ManagementApi.ApiName)]
[Route("decision-response-formatting-test")]
public class DecisionResponseFormattingTestController : ControllerBase
{
    [HttpGet("binary")]
    public Task<IActionResult> Binary()
    {
        var decisionService = ServiceAnswering(new BinaryDecisionAnswer("ask", 0.99), "jev-1.13.0");

        return AskAsync(
            decisionService,
            new BinaryDecisionQuestionModel { Instructions = "Is this spam?" });
    }

    [HttpGet("choice")]
    public Task<IActionResult> Choice()
    {
        var decisionService = ServiceAnswering(new ChoiceDecisionAnswer("ask", "seo", [new DecisionProbability("seo", 0.91), new DecisionProbability("other", 0.09)]));

        return AskAsync(
            decisionService,
            new ChoiceDecisionQuestionModel
            {
                Instructions = "Which topic?",
                Candidates = [new DecisionCandidateModel { Id = "seo" }, new DecisionCandidateModel { Id = "other" }],
            });
    }

    [HttpGet("choice-mixed-case")]
    public Task<IActionResult> ChoiceMixedCase()
    {
        var decisionService = ServiceAnswering(new ChoiceDecisionAnswer("ask", "Billing", [new DecisionProbability("Billing", 0.91), new DecisionProbability("SALES", 0.09)]));

        return AskAsync(
            decisionService,
            new ChoiceDecisionQuestionModel
            {
                Instructions = "Which team?",
                Candidates = [new DecisionCandidateModel { Id = "Billing" }, new DecisionCandidateModel { Id = "SALES" }],
            });
    }

    [HttpGet("unanswered")]
    public Task<IActionResult> Unanswered()
    {
        var decisionService = ServiceAnswering(new UnansweredDecisionAnswer("ask", DecisionKind.Binary) { Reason = DecisionUnansweredReason.Refusal });

        return AskAsync(
            decisionService,
            new BinaryDecisionQuestionModel { Instructions = "Is this person lying?" });
    }

    [HttpGet("score")]
    public Task<IActionResult> Score()
    {
        var decisionService = ServiceAnswering(new ScoreDecisionAnswer("ask", 1.8, [new DecisionProbability("0", 0.05), new DecisionProbability("1", 0.15), new DecisionProbability("2", 0.8)]));

        return AskAsync(
            decisionService,
            new ScoreDecisionQuestionModel
            {
                Instructions = "How good?",
                Levels =
                [
                    new DecisionScoreLevelModel { Description = "poor" },
                    new DecisionScoreLevelModel { Description = "ok" },
                    new DecisionScoreLevelModel { Description = "good" },
                ],
            });
    }

    /// <summary>Mocks GetDecisionAsync to answer the only question in whatever request the controller sends.</summary>
    private static Mock<IAIDecisionService> ServiceAnswering(DecisionAnswer answer, string? modelId = null)
    {
        var service = new Mock<IAIDecisionService>();
        service
            .Setup(x => x.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DecisionResponse([answer]) { ModelId = modelId });
        return service;
    }

    private static Task<IActionResult> AskAsync(Mock<IAIDecisionService> decisionService, DecisionQuestionModel question)
    {
        var experimentalFeatures = new Mock<IAIExperimentalFeatures>();
        experimentalFeatures.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(true);

        var controller = new AskDecisionController(
            decisionService.Object,
            new Mock<IAIProfileService>().Object,
            experimentalFeatures.Object);

        return controller.Ask(new AskDecisionRequestModel { Question = question });
    }
}
