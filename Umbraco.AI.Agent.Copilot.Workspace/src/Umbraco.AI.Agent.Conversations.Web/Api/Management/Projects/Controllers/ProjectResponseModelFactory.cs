using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Maps projects and their shares to response models, resolving people's names with one user lookup per call.
/// </summary>
internal static class ProjectResponseModelFactory
{
    public static async Task<ProjectResponseModel> MapAsync(
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        AIProject project)
        => (await MapAsync(umbracoMapper, userService, [project]))[0];

    public static async Task<IReadOnlyList<ProjectResponseModel>> MapAsync(
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        IReadOnlyList<AIProject> projects)
    {
        var names = await AIUserNames.ResolveAsync(
            userService,
            projects.SelectMany(p =>
                AIAttributionResponses.UserKeys(p.ContextAddedBy, p.Resources).Append(p.UserKey)));

        return projects.Select(project =>
        {
            var model = umbracoMapper.Map<ProjectResponseModel>(project)!;
            model.OwnerName = names[project.UserKey];
            model.HasActiveShares = project.Access == AIConversationAccessLevel.Owner && project.HasActiveShares;
            model.ContextAttributions = AIAttributionResponses.Contexts(project.ContextIds, project.ContextAddedBy, names);
            model.AttributedResources = AIAttributionResponses.Resources(umbracoMapper, project.Resources, names);
            return model;
        }).ToList();
    }

    public static async Task<IReadOnlyList<ProjectShareResponseModel>> MapSharesAsync(
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        IReadOnlyList<AIProjectShare> shares)
    {
        var names = await AIUserNames.ResolveAsync(userService, shares.Select(s => s.SharedWithUserKey));

        return shares.Select(share =>
        {
            var model = umbracoMapper.Map<ProjectShareResponseModel>(share)!;
            model.UserName = names[share.SharedWithUserKey];
            return model;
        }).ToList();
    }

    public static async Task<IReadOnlyList<SharedProjectResponseModel>> MapSummariesAsync(
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        IReadOnlyList<AISharedProjectSummary> summaries)
    {
        var names = await AIUserNames.ResolveAsync(userService, summaries.Select(s => s.OwnerUserKey));

        return summaries.Select(summary =>
        {
            var model = umbracoMapper.Map<SharedProjectResponseModel>(summary)!;
            model.OwnerName = names[summary.OwnerUserKey];
            return model;
        }).ToList();
    }
}
