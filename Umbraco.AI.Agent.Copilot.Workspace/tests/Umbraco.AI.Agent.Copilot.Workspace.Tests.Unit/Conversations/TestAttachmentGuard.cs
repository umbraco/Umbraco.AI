using Moq;

using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

internal static class TestAttachmentGuard
{
    // For tests that never add an attachment: it knows nothing, so it would refuse anything it was asked
    // about.
    public static AIAttachmentAccessGuard Unused()
        => new(
            Mock.Of<IAIContextService>(),
            new AIContextResourceTypeCollection(() => []),
            Mock.Of<IAIEditableModelResolver>(),
            Mock.Of<IUmbracoReadAuthorizer>(),
            Mock.Of<IEntityService>());
}
