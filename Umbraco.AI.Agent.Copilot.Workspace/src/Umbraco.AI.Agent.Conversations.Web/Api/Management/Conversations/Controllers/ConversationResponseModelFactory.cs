using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Controllers;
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
            conversations.SelectMany(c =>
                AIAttributionResponses.UserKeys(c.ContextAddedBy, c.Resources).Append(c.UserKey)));

        return conversations.Select(conversation => Map(umbracoMapper, conversation, names)).ToList();
    }

    public static async Task<IReadOnlyList<MessageResponseModel>> MapMessagesAsync(
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        IReadOnlyList<AIMessage> messages)
    {
        var models = umbracoMapper.MapEnumerable<AIMessage, MessageResponseModel>(messages).ToList();
        var names = await AIUserNames.ResolveAsync(
            userService,
            models.Select(m => m.SenderUserKey).OfType<Guid>()
                .Concat(models.SelectMany(m => m.ToolApprovals).Select(a => a.UserKey)));

        foreach (var model in models)
        {
            model.SenderName = model.SenderUserKey is { } sender ? names[sender] : null;
            foreach (var approval in model.ToolApprovals)
            {
                approval.UserName = names[approval.UserKey];
            }
        }

        return models;
    }

    private static ConversationResponseModel Map(
        IUmbracoMapper umbracoMapper,
        AIConversation conversation,
        IReadOnlyDictionary<Guid, string> names)
    {
        var model = umbracoMapper.Map<ConversationResponseModel>(conversation)!;

        // Who it is shared with is the owner's to see, and a member of the chat alone isn't told its project.
        if (conversation.Access != AIConversationAccessLevel.Owner)
        {
            model.HasActiveShares = false;
        }

        model.StartedByName = names[conversation.UserKey];

        if (conversation.HidesProject)
        {
            model.ProjectId = null;
        }

        model.ContextAttributions = AIAttributionResponses.Contexts(
            conversation.ContextIds, conversation.ContextAddedBy, names);
        model.AttributedResources = AIAttributionResponses.Resources(umbracoMapper, conversation.Resources, names);

        return model;
    }
}
