using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Common;

/// <summary>
/// Says <c>isArchived</c> may be left out of a conversation update. The document otherwise marks every
/// non-nullable property required, and the property can't be nullable without breaking its released signature.
/// </summary>
internal sealed class OptionalIsArchivedSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (context.JsonTypeInfo.Type == typeof(UpdateConversationRequestModel))
        {
            schema.Required?.Remove("isArchived");
        }

        return Task.CompletedTask;
    }
}
