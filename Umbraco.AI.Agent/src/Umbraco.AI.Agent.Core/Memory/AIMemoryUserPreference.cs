using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Infrastructure.Persistence.Querying;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// A user's own "let agents remember things about me" switch, kept with the CMS's user data.
/// </summary>
/// <remarks>
/// Nothing is stored until the user flips the switch, so an untouched switch follows the site policy.
/// </remarks>
internal sealed class AIMemoryUserPreference : IAIMemoryUserPreference
{
    internal const string Group = "Umbraco.AI.Agent";
    internal const string Identifier = "Memory.AboutYouEnabled";

    private readonly IUserDataService _userDataService;

    public AIMemoryUserPreference(IUserDataService userDataService)
        => _userDataService = userDataService;

    /// <inheritdoc />
    public async Task<bool?> GetAboutYouEnabledAsync(Guid userKey, CancellationToken cancellationToken = default)
    {
        var existing = await FindAsync(userKey);
        return existing is not null && bool.TryParse(existing.Value, out var enabled) ? enabled : null;
    }

    /// <inheritdoc />
    public async Task<Attempt<UserDataOperationStatus>> SetAboutYouEnabledAsync(
        Guid userKey,
        bool enabled,
        CancellationToken cancellationToken = default)
    {
        var value = enabled ? bool.TrueString : bool.FalseString;
        var existing = await FindAsync(userKey);

        if (existing is not null)
        {
            existing.Value = value;
            var updated = await _userDataService.UpdateAsync(existing);
            return updated.Success
                ? Attempt<UserDataOperationStatus>.Succeed(updated.Status)
                : Attempt<UserDataOperationStatus>.Fail(updated.Status);
        }

        var created = await _userDataService.CreateAsync(new UserData
        {
            Key = Guid.NewGuid(),
            UserKey = userKey,
            Group = Group,
            Identifier = Identifier,
            Value = value
        });

        return created.Success
            ? Attempt<UserDataOperationStatus>.Succeed(created.Status)
            : Attempt<UserDataOperationStatus>.Fail(created.Status);
    }

    private async Task<IUserData?> FindAsync(Guid userKey)
    {
        var page = await _userDataService.GetAsync(0, 1, new Filter
        {
            UserKeys = [userKey],
            Groups = [Group],
            Identifiers = [Identifier]
        });

        return page.Items.FirstOrDefault();
    }

    private sealed class Filter : IUserDataFilter
    {
        public ICollection<Guid>? UserKeys { get; set; }

        public ICollection<string>? Groups { get; set; }

        public ICollection<string>? Identifiers { get; set; }
    }
}
