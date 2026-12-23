using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Extensions;

internal static class UserServiceExtensions
{
    /// <summary>
    /// Whether the key belongs to a user who can use the backoffice: they exist and are neither disabled nor
    /// locked out.
    /// </summary>
    internal static async Task<bool> IsUsableBackOfficeUserAsync(this IUserService userService, Guid userKey)
    {
        IUser? user = await userService.GetAsync(userKey);
        return user is { IsApproved: true, IsLockedOut: false };
    }
}
