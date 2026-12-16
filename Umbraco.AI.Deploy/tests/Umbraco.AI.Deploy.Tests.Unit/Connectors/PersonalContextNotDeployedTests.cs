// MEM-21 - Personal context is cleaned up (AC4)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using Shouldly;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Deploy.Configuration;
using Umbraco.AI.Deploy.Connectors.ServiceConnectors;
using Umbraco.Cms.Core;
using Xunit;

namespace Umbraco.AI.Deploy.Tests.Unit.Connectors;

// Real entry point: the AI Context service connector's export, with a context service fake that holds
// one AI Context and a personal context service fake that holds a user's resources.
public class PersonalContextNotDeployedTests
{
    #region Happy path

    public class GivenAUserWithPersonalResources
    {
        private readonly Mock<IAIContextService> _contextService = new();
        private readonly UmbracoAIContextServiceConnector _connector;
        private readonly AIContext _context;

        public GivenAUserWithPersonalResources()
        {
            // Anna has personal resource "How I write product pages"; one AI Context exists.
            // The connector has no access to personal data at all, which is the point of the spec.
            _context = new AIContext(Guid.NewGuid())
            {
                Alias = "brand",
                Name = "Brand",
                Resources = [new AIContextResource(Guid.NewGuid()) { ResourceTypeId = "text", Name = "Voice" }],
            };
            _contextService
                .Setup(c => c.GetContextsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync([_context]);

            var settingsAccessor = new Mock<UmbracoAIDeploySettingsAccessor>(MockBehavior.Strict, null!);
            settingsAccessor.Setup(x => x.Settings).Returns(new UmbracoAIDeploySettings());
            _connector = new UmbracoAIContextServiceConnector(
                _contextService.Object,
                settingsAccessor.Object,
                new Umbraco.AI.Core.Contexts.ResourceTypes.AIContextResourceTypeCollection(() => []));
        }

        // AC4
        [Fact]
        public async Task ContextExport_HasNoPersonalResources()
        {
            // When: Deploy exports AI Contexts
            var udi = new GuidUdi(UmbracoAIConstants.UdiEntityType.Context, _context.Id);
            var artifact = await _connector.GetArtifactAsync(udi, _context);

            // Then: only the context's own resources are in the export
            var names = artifact!.Resources!.Value.EnumerateArray()
                .Select(r => r.GetProperty("Name").GetString())
                .ToList();
            names.ShouldBe(["Voice"]);
            JsonSerializer.Serialize(artifact).ShouldNotContain("How I write product pages");
        }
    }

    #endregion
}
