using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Reads and writes a user's personal memory switch.
/// </summary>
internal interface IAIMemoryUserPreference
{
    /// <summary>
    /// Gets what the user chose, or <c>null</c> when they never flipped the switch.
    /// </summary>
    Task<bool?> GetAboutYouEnabledAsync(Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores the user's choice.
    /// </summary>
    Task<Attempt<UserDataOperationStatus>> SetAboutYouEnabledAsync(Guid userKey, bool enabled, CancellationToken cancellationToken = default);
}
