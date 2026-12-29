using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Web.Api.Management.Common;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;

public class OptionalIsArchivedSchemaTransformerTests
{
    [Theory]
    [InlineData(typeof(UpdateConversationRequestModel), new[] { "isPinned" })]
    [InlineData(typeof(ConversationResponseModel), new[] { "isArchived", "isPinned" })]
    public async Task OnlyTheUpdateRequest_MayLeaveTheArchiveOut(Type type, string[] required)
    {
        var schema = new OpenApiSchema { Required = new HashSet<string> { "isArchived", "isPinned" } };
        var context = new OpenApiSchemaTransformerContext
        {
            DocumentName = "test",
            JsonTypeInfo = new DefaultJsonTypeInfoResolver().GetTypeInfo(type, new JsonSerializerOptions())!,
            JsonPropertyInfo = null,
            ParameterDescription = null,
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
        };

        await new OptionalIsArchivedSchemaTransformer().TransformAsync(schema, context, CancellationToken.None);

        schema.Required.Order().ShouldBe(required);
    }
}
