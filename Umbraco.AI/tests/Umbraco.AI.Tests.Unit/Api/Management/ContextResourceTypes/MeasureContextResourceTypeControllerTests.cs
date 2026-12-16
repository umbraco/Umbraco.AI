// MT10 AC1/AC8: the measure endpoint. MT11 AC1/AC2: the default injection mode on the type listing.
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Web.Api.Management.ContextResourceTypes.Controllers;
using Umbraco.AI.Web.Api.Management.ContextResourceTypes.Models;

using Xunit;

namespace Umbraco.AI.Tests.Unit.Api.Management.ContextResourceTypes;

public class MeasureContextResourceTypeControllerTests
{
    private static MeasureContextResourceTypeController CreateSut(
        IAIContextResourceType resourceType,
        IAIEditableModelResolver? resolver = null,
        int limit = 20_000)
        => new(
            new AIContextResourceTypeCollection(() => [resourceType]),
            resolver ?? new JsonResolver(),
            Options.Create(new AIContextOptions { InjectedResourceMaxCharacters = limit }));

    private static MeasureContextResourceRequestModel Request(object? settings = null)
        => new() { Settings = settings ?? JsonDocument.Parse("""{"value":"x"}""").RootElement.Clone() };

    private static async Task<ContextResourceMeasurementResponseModel> MeasureOkAsync(
        MeasureContextResourceTypeController sut, string id = "stub")
    {
        var result = await sut.MeasureContextResource(id, Request());
        return result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<ContextResourceMeasurementResponseModel>();
    }

    public class GivenAMeasurableResourceType
    {
        private readonly StubResourceType _type = new()
        {
            Measurement = new AIContextResourceMeasurement
            {
                Characters = 120,
                Words = 20,
                Status = AIContextResourceMeasurementStatus.Ok,
                Detail = "Read from a.pdf, 42 pages.",
            }
        };

        [Fact]
        public async Task ItReturnsTheCharacters()
            => (await MeasureOkAsync(CreateSut(_type))).Characters.ShouldBe(120);

        [Fact]
        public async Task ItReturnsTheWords()
            => (await MeasureOkAsync(CreateSut(_type))).Words.ShouldBe(20);

        [Fact]
        public async Task ItReturnsTheStatus()
            => (await MeasureOkAsync(CreateSut(_type))).Status.ShouldBe(ContextResourceMeasurementStatusModel.Ok);

        [Fact]
        public async Task ItReturnsTheDetail()
            => (await MeasureOkAsync(CreateSut(_type))).Detail.ShouldBe("Read from a.pdf, 42 pages.");

        [Fact]
        public async Task ItReturnsTheConfiguredAlwaysLimit()
            => (await MeasureOkAsync(CreateSut(_type, limit: 1234))).AlwaysLimitCharacters.ShouldBe(1234);

        [Fact]
        public async Task ItMeasuresWithTheRawSettings()
        {
            var raw = Request();

            await CreateSut(_type).MeasureContextResource("stub", raw);

            _type.ReceivedSettings.ShouldBeSameAs(raw.Settings);
        }

        [Fact]
        public async Task TheStatusIsWrittenInCamelCase()
        {
            var model = await MeasureOkAsync(CreateSut(_type));

            JsonSerializer.Serialize(model, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Converters = { new JsonStringEnumConverter() } })
                .ShouldContain("\"status\":\"ok\"");
        }
    }

    public class GivenAnUnavailableResource
    {
        private readonly StubResourceType _type = new()
        {
            Measurement = AIContextResourceMeasurement.WithoutCounts(AIContextResourceMeasurementStatus.Unavailable),
        };

        [Fact]
        public async Task ItStillReturnsOk()
            => (await CreateSut(_type).MeasureContextResource("stub", Request())).ShouldBeOfType<OkObjectResult>();

        [Fact]
        public async Task TheStatusIsUnavailable()
            => (await MeasureOkAsync(CreateSut(_type))).Status.ShouldBe(ContextResourceMeasurementStatusModel.Unavailable);

        [Fact]
        public async Task ThereAreNoCounts()
        {
            var model = await MeasureOkAsync(CreateSut(_type));

            (model.Characters, model.Words).ShouldBe((null, null));
        }
    }

    public class GivenEveryMeasurementStatus
    {
        public static TheoryData<AIContextResourceMeasurementStatus, ContextResourceMeasurementStatusModel> Pairs()
        {
            var data = new TheoryData<AIContextResourceMeasurementStatus, ContextResourceMeasurementStatusModel>();
            foreach (var status in Enum.GetValues<AIContextResourceMeasurementStatus>())
            {
                data.Add(status, Enum.Parse<ContextResourceMeasurementStatusModel>(status.ToString()));
            }

            return data;
        }

        [Theory]
        [MemberData(nameof(Pairs))]
        public async Task TheStatusMapsToTheMatchingApiStatus(
            AIContextResourceMeasurementStatus status, ContextResourceMeasurementStatusModel expected)
        {
            var type = new StubResourceType { Measurement = AIContextResourceMeasurement.WithoutCounts(status) };

            (await MeasureOkAsync(CreateSut(type))).Status.ShouldBe(expected);
        }
    }

    public class GivenSettingsThatDoNotBind
    {
        private readonly IActionResult _result;

        public GivenSettingsThatDoNotBind()
        {
            var type = new StubResourceType();
            _result = CreateSut(type, new ThrowingResolver()).MeasureContextResource("stub", Request()).GetAwaiter().GetResult();
            Type = type;
        }

        private StubResourceType Type { get; }

        [Fact]
        public void ItReturnsBadRequest()
            => _result.ShouldBeOfType<BadRequestObjectResult>();

        [Fact]
        public void ThereIsNoMeasuring()
            => Type.MeasureCount.ShouldBe(0);
    }

    public class GivenTextWithALiteralDollarPrefix
    {
        [Fact]
        public async Task ItIsResolvedOnceAndMeasured()
        {
            var resolver = new Umbraco.AI.Core.EditableModels.AIEditableModelResolver(
                new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
            var infrastructure = new Mock<IAIContextResourceTypeInfrastructure>();
            infrastructure.SetupGet(i => i.ModelResolver).Returns(resolver);
            infrastructure.SetupGet(i => i.SchemaBuilder).Returns(new Mock<IAIEditableModelSchemaBuilder>().Object);
            var sut = CreateSut(
                new Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn.TextResourceType(infrastructure.Object),
                resolver);
            var settings = JsonDocument.Parse("""{"content":"$$5 off"}""").RootElement.Clone();

            var result = await sut.MeasureContextResource("text", new MeasureContextResourceRequestModel { Settings = settings });

            result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<ContextResourceMeasurementResponseModel>()
                .Characters.ShouldBe(6);
        }
    }

    public class GivenAResourceTypeWithNoSettings
    {
        [Fact]
        public async Task ItMeasuresWithNullSettings()
        {
            var type = new StubResourceType { HasSettings = false };

            await MeasureOkAsync(CreateSut(type, new ThrowingResolver()));

            type.MeasureCount.ShouldBe(1);
            type.ReceivedSettings.ShouldBeNull();
        }
    }

    public class GivenAnUnknownResourceType
    {
        [Fact]
        public async Task ItReturnsNotFound()
            => (await CreateSut(new StubResourceType()).MeasureContextResource("nope", Request()))
                .ShouldBeOfType<NotFoundObjectResult>();
    }

    public class GivenAnInternalResourceType
    {
        [Fact]
        public async Task ItReturnsNotFound()
            => (await CreateSut(new StubResourceType { Internal = true }).MeasureContextResource("stub", Request()))
                .ShouldBeOfType<NotFoundObjectResult>();

        [Fact]
        public async Task ItIsNeverMeasured()
        {
            var type = new StubResourceType { Internal = true };

            await CreateSut(type).MeasureContextResource("stub", Request());

            type.MeasureCount.ShouldBe(0);
        }
    }

    // Hand written, not a Moq mock: a mock would return default values and hide a missing default member.
    private sealed class StubResourceType : IAIContextResourceType
    {
        public AIContextResourceMeasurement Measurement { get; set; } = AIContextResourceMeasurement.FromText("x");
        public bool HasSettings { get; set; } = true;
        public bool Internal { get; set; }
        public int MeasureCount { get; private set; }
        public object? ReceivedSettings { get; private set; }

        public string Id => "stub";
        public string Name => "Stub";
        public string? Description => null;
        public string? Icon => null;
        public bool IsInternal => Internal;
        public Type? SettingsType => HasSettings ? typeof(StubSettings) : null;
        public Type? DataType => null;
        public AIEditableModelSchema? GetSettingsSchema() => null;
        public Task<object?> ResolveDataAsync(object? settings, CancellationToken cancellationToken = default) => Task.FromResult<object?>(null);
        public string FormatDataForLlm(object? data) => string.Empty;

        public Task<AIContextResourceMeasurement> MeasureAsync(object? settings, CancellationToken cancellationToken = default)
        {
            MeasureCount++;
            ReceivedSettings = settings;
            return Task.FromResult(Measurement);
        }
    }

    private sealed class StubSettings
    {
        [JsonPropertyName("value")]
        public string? Value { get; set; }
    }

    private sealed class JsonResolver : IAIEditableModelResolver
    {
        public TModel? ResolveModel<TModel>(object? data, AIEditableModelSchema? schema = null)
            where TModel : class, new()
            => data is JsonElement element ? element.Deserialize<TModel>() : data as TModel;
    }

    private sealed class ThrowingResolver : IAIEditableModelResolver
    {
        public TModel? ResolveModel<TModel>(object? data, AIEditableModelSchema? schema = null)
            where TModel : class, new()
            => throw new InvalidOperationException("Validation failed.");

        public object? ResolveModel(Type modelType, object? data, AIEditableModelSchema? schema = null)
            => throw new InvalidOperationException("Validation failed.");
    }
}
