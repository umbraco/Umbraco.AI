using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Core.Settings;

namespace Umbraco.AI.Agent.Core.Memory;

/// <inheritdoc />
internal sealed class AIEffectiveMemoryResolver : IAIEffectiveMemoryResolver
{
    private readonly IAISettingsService _settingsService;
    private readonly IAIMemoryUserPreference _userPreference;

    public AIEffectiveMemoryResolver(IAISettingsService settingsService, IAIMemoryUserPreference userPreference)
    {
        _settingsService = settingsService;
        _userPreference = userPreference;
    }

    /// <inheritdoc />
    public async Task<AIEffectiveMemory> ResolveAsync(
        AIAgentMemoryMode agentMode,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var siteEnabled = await _settingsService.GetSettingValueAsync<bool>(AIMemorySettings.EnabledKey, cancellationToken);
        var policy = await _settingsService.GetSettingValueAsync<AIPersonalMemoryPolicy>(AIMemorySettings.PersonalMemoryKey, cancellationToken);

        // R1, R1c: off for the agent, or off for the site, means no memory whatever else is set.
        if (agentMode == AIAgentMemoryMode.Off || !siteEnabled)
        {
            return Build(agentMode, siteEnabled, policy, personalSwitch: false, AIAgentMemoryMode.Off);
        }

        // R1a: a Work agent never needs the user's switch.
        if (agentMode == AIAgentMemoryMode.Work)
        {
            return Build(agentMode, siteEnabled, policy, personalSwitch: false, AIAgentMemoryMode.Work);
        }

        // R1d, R1e, R1f
        var personalSwitch = await ResolvePersonalSwitchAsync(userKey, policy, cancellationToken);

        return Build(agentMode, siteEnabled, policy, personalSwitch,
            personalSwitch ? AIAgentMemoryMode.WorkAndPerson : AIAgentMemoryMode.Work);
    }

    /// <inheritdoc />
    public async Task<bool> ResolvePersonalSwitchAsync(Guid userKey, CancellationToken cancellationToken = default)
    {
        var policy = await _settingsService.GetSettingValueAsync<AIPersonalMemoryPolicy>(AIMemorySettings.PersonalMemoryKey, cancellationToken);
        return await ResolvePersonalSwitchAsync(userKey, policy, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AIMemoryOperationStatus> SetPersonalSwitchAsync(Guid userKey, bool enabled, CancellationToken cancellationToken = default)
    {
        var policy = await _settingsService.GetSettingValueAsync<AIPersonalMemoryPolicy>(AIMemorySettings.PersonalMemoryKey, cancellationToken);
        if (policy == AIPersonalMemoryPolicy.NotAllowed)
        {
            return AIMemoryOperationStatus.AboutYouNotAllowed;
        }

        var saved = await _userPreference.SetAboutYouEnabledAsync(userKey, enabled, cancellationToken);
        return saved.Success ? AIMemoryOperationStatus.Success : AIMemoryOperationStatus.PreferenceNotSaved;
    }

    private async Task<bool> ResolvePersonalSwitchAsync(Guid userKey, AIPersonalMemoryPolicy policy, CancellationToken cancellationToken)
    {
        if (policy == AIPersonalMemoryPolicy.NotAllowed)
        {
            return false;
        }

        return await _userPreference.GetAboutYouEnabledAsync(userKey, cancellationToken)
            ?? policy == AIPersonalMemoryPolicy.Allowed;
    }

    private static AIEffectiveMemory Build(
        AIAgentMemoryMode agentMode,
        bool siteEnabled,
        AIPersonalMemoryPolicy policy,
        bool personalSwitch,
        AIAgentMemoryMode effective)
        => new(effective, new AIMemoryInputs(agentMode, siteEnabled, policy, personalSwitch));
}
