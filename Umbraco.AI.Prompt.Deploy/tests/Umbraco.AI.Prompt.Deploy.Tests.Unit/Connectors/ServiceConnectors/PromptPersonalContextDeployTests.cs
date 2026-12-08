// MEM-20 — Builders choose per prompt (AC10, AC11)
using System;
using System.Threading;
using System.Threading.Tasks;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Deploy.Configuration;
using Umbraco.AI.Prompt.Core.Prompts;
using Umbraco.AI.Prompt.Deploy.Artifacts;
using Umbraco.AI.Prompt.Deploy.Connectors.ServiceConnectors;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Deploy;
using Umbraco.Cms.Core.Services;

using Xunit;

namespace Umbraco.AI.Prompt.Deploy.Tests.Unit.Connectors.ServiceConnectors;

// Real entry point: UmbracoAIPromptServiceConnector, set up as in UmbracoAIPromptServiceConnectorTests
// (the IncludeEntityContext cases).
public class PromptPersonalContextDeployTests
{
    private static (UmbracoAIPromptServiceConnector Connector, Func<AIPrompt?> Saved) CreateConnector()
    {
        var writer = new Mock<IAIPromptUnrestrictedWriter>();
        var settingsAccessor = new Mock<UmbracoAIDeploySettingsAccessor>(MockBehavior.Strict, null!);
        settingsAccessor.Setup(x => x.Settings).Returns(new UmbracoAIDeploySettings());

        var connector = new UmbracoAIPromptServiceConnector(
            new Mock<IAIProfileService>().Object,
            settingsAccessor.Object,
            new Mock<IUserGroupService>().Object,
            new Mock<IAIPromptUnrestrictedReader>().Object,
            writer.Object);

        AIPrompt? saved = null;
        writer
            .Setup(x => x.SavePromptUnrestrictedAsync(It.IsAny<AIPrompt>(), It.IsAny<CancellationToken>()))
            .Callback<AIPrompt, CancellationToken>((p, _) => saved = p)
            .ReturnsAsync((AIPrompt p, CancellationToken _) => p);

        return (connector, () => saved);
    }

    private static async Task<AIPrompt?> ImportAsync(AIPromptArtifact artifact)
    {
        var (connector, saved) = CreateConnector();
        var state = new ArtifactDeployState<AIPromptArtifact, AIPrompt>(artifact, null, connector, 3);
        await connector.ProcessAsync(state, Mock.Of<IDeployContext>(), 3);
        return saved();
    }

    #region Happy path

    public class GivenAPromptWithItOn
    {
        // AC10
        [Fact]
        public async Task Artifact_HasTrue()
        {
            var (connector, _) = CreateConnector();
            var prompt = new AIPrompt { Alias = "p", Name = "P", Instructions = "i", IncludePersonalContext = true };

            var artifact = await connector.GetArtifactAsync(new GuidUdi("umbraco-ai-prompt", prompt.Id), prompt);

            artifact.ShouldNotBeNull().IncludePersonalContext.ShouldBeTrue();
        }
    }

    public class GivenAnArtifactWithItOn
    {
        // AC11
        [Fact]
        public async Task SavedPrompt_HasTrue()
        {
            var artifact = new AIPromptArtifact(new GuidUdi("umbraco-ai-prompt", Guid.NewGuid()))
            {
                Alias = "p",
                Name = "P",
                Instructions = "i",
                IncludePersonalContext = true,
            };

            var saved = await ImportAsync(artifact);

            saved.ShouldNotBeNull().IncludePersonalContext.ShouldBeTrue();
        }
    }

    #endregion

    #region Sad path

    public class GivenAnOlderArtifactWithoutTheField
    {
        [Fact]
        public async Task SavedPrompt_HasFalse()
        {
            // An artifact exported before the field existed never sets it, so it keeps the default.
            var older = new AIPromptArtifact(new GuidUdi("umbraco-ai-prompt", Guid.NewGuid()))
            {
                Alias = "p",
                Name = "P",
                Instructions = "i",
            };

            var saved = await ImportAsync(older);

            saved.ShouldNotBeNull().IncludePersonalContext.ShouldBeFalse();
        }
    }

    #endregion
}
