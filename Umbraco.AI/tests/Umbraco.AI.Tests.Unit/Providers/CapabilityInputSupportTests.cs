// MT9 — Providers say which models read PDFs (AC4: the model list carries input.pdf)
//
// Mirrors CapabilitySettingsSupportTests. Assumed: AIModelInputSupport.ToMetadata() writes
// AIModelMetadataKeys.InputPdf only when Pdf is not null, and SupportsPdfInput() returns bool?.
using Microsoft.Extensions.AI;

using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Extensions;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Providers;

public class CapabilityInputSupportTests
{
    private static readonly FakeProviderSettings Settings = new();

    private static async Task<AIModelDescriptor> ModelAsync(string modelId)
    {
        IAICapability capability = new InputDeclaringChatCapability();
        var models = await capability.GetModelsAsync(Settings);
        return models.Single(m => m.Model.ModelId == modelId);
    }

    public class GivenAProviderThatDeclaresPdfInputForAModel
    {
        [Fact]
        public async Task TheModelsMetadataCarriesInputPdf()
            => (await ModelAsync("pdf-model")).Metadata.ContainsKey(AIModelMetadataKeys.InputPdf).ShouldBeTrue();

        [Fact]
        public async Task TheModelReadsBackAsSupportingPdfInput()
            => (await ModelAsync("pdf-model")).SupportsPdfInput().ShouldBe(true);

        [Fact]
        public async Task AModelDeclaredFalseReadsBackAsNotSupportingIt()
            => (await ModelAsync("no-pdf-model")).SupportsPdfInput().ShouldBe(false);
    }

    // Sad path

    public class GivenAProviderThatSaysNothingAboutAModel
    {
        [Fact]
        public async Task TheMetadataLeavesTheKeyAbsent()
            => (await ModelAsync("silent-model")).Metadata.ContainsKey(AIModelMetadataKeys.InputPdf).ShouldBeFalse();

        [Fact]
        public async Task TheModelReadsBackAsUndeclared()
            => (await ModelAsync("silent-model")).SupportsPdfInput().ShouldBeNull();
    }

    public class GivenACapabilityThatDoesNotImplementTheHook
    {
        [Fact]
        public void TheInterfaceDefaultDeclaresNothing()
        {
            IAICapability capability = new BareCapability();
            capability.GetInputSupport("any").Pdf.ShouldBeNull();
        }
    }

    // Hand-written stub: Moq would not exercise the default interface member.
    private sealed class BareCapability : IAICapability
    {
        public AICapability Kind => AICapability.Chat;

        public Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(object? settings = null, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>([]);
    }

    private sealed class InputDeclaringChatCapability()
        : AIChatCapabilityBase<FakeProviderSettings>(new FakeAIProvider())
    {
        public override AIModelInputSupport GetInputSupport(string modelId)
            => modelId switch
            {
                "pdf-model" => new AIModelInputSupport { Pdf = true },
                "no-pdf-model" => new AIModelInputSupport { Pdf = false },
                _ => new AIModelInputSupport(),
            };

        protected override Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
            FakeProviderSettings settings, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>(
            [
                new AIModelDescriptor(new AIModelRef("test", "pdf-model"), "Pdf Model"),
                new AIModelDescriptor(new AIModelRef("test", "no-pdf-model"), "No Pdf Model"),
                new AIModelDescriptor(new AIModelRef("test", "silent-model"), "Silent Model"),
            ]);

        protected override IChatClient CreateClient(FakeProviderSettings settings, string? modelId)
            => throw new NotSupportedException();
    }
}
