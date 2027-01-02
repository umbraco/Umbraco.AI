using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Web.Api.Management.Context.Models;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Mapping;

/// <summary>
/// UmbracoMapper definitions for conversation models.
/// </summary>
internal sealed class ConversationMapDefinition : IMapDefinition
{
    /// <inheritdoc />
    public void DefineMaps(IUmbracoMapper mapper)
    {
        mapper.Define<AIConversation, ConversationResponseModel>((_, _) => new ConversationResponseModel(), MapToResponse);
        mapper.Define<AIMessage, MessageResponseModel>((_, _) => new MessageResponseModel(), MapToResponse);
        mapper.Define<CreateConversationRequestModel, AIConversation>((_, _) => new AIConversation(), MapFromCreate);
        mapper.Define<UpdateConversationRequestModel, AIConversation>((_, _) => new AIConversation(), MapFromUpdate);
    }

    // Names need a lookup, so ConversationResponseModelFactory fills them in.
    // Umbraco.Code.MapAll -ContextAttributions -AttributedResources -StartedByName
    private static void MapToResponse(AIConversation source, ConversationResponseModel target, MapperContext context)
    {
        target.Id = source.Id;
        target.ProjectId = source.ProjectId;
        target.Title = source.Title;
        target.AgentIdOrAlias = source.AgentIdOrAlias;
        target.ProfileId = source.ProfileId;
        target.ContextIds = source.ContextIds.ToArray();
        target.Resources = context.MapEnumerable<AIAttachedResource, ContextResourceModel>(source.Resources);
        target.IsPinned = source.IsPinned;
        target.IsArchived = source.IsArchived;
        target.IsArchivedForEveryone = source.IsArchivedForEveryone;
        target.DateCreated = source.DateCreated;
        target.DateModified = source.DateModified;
        target.LastMessageAt = source.LastMessageAt;
        target.HasActiveShares = source.HasActiveShares;
        target.Access = source.Access.ToString();
        target.StartedByUserKey = source.UserKey;
        target.IsStandingIn = source.IsStandingIn;
    }

    // Umbraco.Code.MapAll -SenderName
    private static void MapToResponse(AIMessage source, MessageResponseModel target, MapperContext context)
    {
        target.Id = source.Id;
        target.Sequence = source.Sequence;
        target.Role = source.Role;
        target.ContentJson = source.ContentJson;
        target.ContentText = source.ContentText;
        target.InputTokens = source.InputTokens;
        target.OutputTokens = source.OutputTokens;
        target.AgentId = source.AgentId;
        target.SenderUserKey = source.Role == "user" ? source.SenderUserKey : null;
        // Only a user message keeps its AG-UI id: a streamed reply's ids aren't the ones stored.
        target.AguiMessageId = source.Role == "user"
            ? AIStoredMessageMapper.TryDeserialize(source.ContentJson)?.MessageId
            : null;
        target.DateCreated = source.DateCreated;
        target.ToolApprovals = source.ToolApprovals
            .Select(a => new ToolApprovalResponseModel
            {
                ToolCallId = a.ToolCallId,
                Status = a.Status.ToString(),
                CancelReason = a.CancelReason?.ToString(),
                UserKey = a.UserKey,
            })
            .ToList();
    }

    // Umbraco.Code.MapAll -Id -UserKey -IsPinned -IsArchived -IsArchivedForEveryone -DateCreated -DateModified -LastMessageAt -Version -HasActiveShares -ContextAddedBy -Access -IsStandingIn -HidesProject -KeepsStoredArchive
    private static void MapFromCreate(CreateConversationRequestModel source, AIConversation target, MapperContext context)
    {
        target.ProjectId = source.ProjectId;
        target.Title = source.Title;
        target.AgentIdOrAlias = source.AgentIdOrAlias;
        target.ProfileId = source.ProfileId;
        target.ContextIds = source.ContextIds.ToList();
        target.Resources = context.MapEnumerable<ContextResourceModel, AIAttachedResource>(source.Resources);
    }

    // Umbraco.Code.MapAll -Id -UserKey -IsArchivedForEveryone -DateCreated -DateModified -LastMessageAt -Version -HasActiveShares -ContextAddedBy -Access -IsStandingIn -HidesProject
    private static void MapFromUpdate(UpdateConversationRequestModel source, AIConversation target, MapperContext context)
    {
        target.Title = source.Title;
        target.ProjectId = source.ProjectId;
        target.AgentIdOrAlias = source.AgentIdOrAlias;
        target.ProfileId = source.ProfileId;
        target.ContextIds = source.ContextIds.ToList();
        target.Resources = context.MapEnumerable<ContextResourceModel, AIAttachedResource>(source.Resources);
        target.IsPinned = source.IsPinned;
        target.IsArchived = source.IsArchived;
        target.KeepsStoredArchive = !source.IsArchivedSent;
    }
}
