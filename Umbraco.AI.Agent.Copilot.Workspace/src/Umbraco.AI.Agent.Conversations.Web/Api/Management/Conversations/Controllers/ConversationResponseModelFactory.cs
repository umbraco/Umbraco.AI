using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Models;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Web.Api.Management.Context.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Maps conversations and their messages to response models, resolving the names of the people who attached
/// or sent things with one user lookup per call.
/// </summary>
internal static class ConversationResponseModelFactory
{
    public static async Task<ConversationResponseModel> MapAsync(
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        AIConversation conversation)
        => (await MapAsync(umbracoMapper, userService, [conversation]))[0];

    public static async Task<IReadOnlyList<ConversationResponseModel>> MapAsync(
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        IReadOnlyList<AIConversation> conversations)
    {
        var names = await AIUserNames.ResolveAsync(
            userService,
            conversations.SelectMany(c => c.ContextAddedBy.Values
                .Concat(c.Resources.Select(r => r.AddedByUserKey).OfType<Guid>())));

        return conversations.Select(conversation => Map(umbracoMapper, conversation, names)).ToList();
    }

    public static async Task<IReadOnlyList<MessageResponseModel>> MapMessagesAsync(
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        IReadOnlyList<AIMessage> messages)
    {
        var models = umbracoMapper.MapEnumerable<AIMessage, MessageResponseModel>(messages).ToList();
        var names = await AIUserNames.ResolveAsync(userService, models.Select(m => m.SenderUserKey).OfType<Guid>());

        foreach (var model in models)
        {
            model.SenderName = model.SenderUserKey is { } sender ? names[sender] : null;
        }

        return models;
    }

    private static ConversationResponseModel Map(
        IUmbracoMapper umbracoMapper,
        AIConversation conversation,
        IReadOnlyDictionary<Guid, string> names)
    {
        var model = umbracoMapper.Map<ConversationResponseModel>(conversation)!;

        // Pinning and who it is shared with are the owner's, and a member of the chat alone isn't told its project.
        if (conversation.Access != AIConversationAccessLevel.Owner)
        {
            model.IsPinned = false;
            model.HasActiveShares = false;
        }

        if (conversation.HidesProject)
        {
            model.ProjectId = null;
        }

        model.ContextAttributions = conversation.ContextIds
            .Where(conversation.ContextAddedBy.ContainsKey)
            .Select(id => new ContextAttributionResponseModel
            {
                ContextId = id,
                AddedByUserKey = conversation.ContextAddedBy[id],
                AddedByName = names[conversation.ContextAddedBy[id]],
            })
            .ToList();

        model.AttributedResources = conversation.Resources
            .Select(resource =>
            {
                var attributed = AttributedResourceResponseModel.From(umbracoMapper.Map<ContextResourceModel>(resource)!);
                attributed.AddedByUserKey = resource.AddedByUserKey;
                attributed.AddedByName = resource.AddedByUserKey is { } key ? names[key] : null;
                return attributed;
            })
            .ToList();

        return model;
    }
}
