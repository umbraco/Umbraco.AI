using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Deploy;
using Umbraco.AI.Deploy.Configuration;
using Umbraco.AI.Deploy.Connectors.ServiceConnectors;
using Umbraco.AI.Prompt.Core.Prompts;
using Umbraco.AI.Prompt.Deploy.Artifacts;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Deploy;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Prompt.Deploy.Connectors.ServiceConnectors;

/// <summary>
/// Service connector for Umbraco AI Prompts, responsible for connecting the deployment process to the IAIPromptService to retrieve and save prompts during deployment.
/// </summary>
[UdiDefinition(UmbracoAIPromptConstants.UdiEntityType.Prompt, UdiType.GuidUdi)]
public class UmbracoAIPromptServiceConnector
    : UmbracoAIProfileDependentEntityServiceConnectorBase<AIPromptArtifact, AIPrompt>
{
    private readonly IAIPromptUnrestrictedReader _promptReader;
    private readonly IAIPromptUnrestrictedWriter _promptWriter;
    private readonly IUserGroupService _userGroupService;

    /// <summary>
    /// Initializes a new instance of the <see cref="UmbracoAIPromptServiceConnector"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an IUserGroupService. Will be removed in v20.")]
    public UmbracoAIPromptServiceConnector(
        IAIPromptService promptService,
        IAIProfileService profileService,
        UmbracoAIDeploySettingsAccessor settingsAccessor)
        : this(
            promptService,
            profileService,
            settingsAccessor,
            StaticServiceProvider.Instance.GetRequiredService<IUserGroupService>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UmbracoAIPromptServiceConnector"/> class.
    /// </summary>
    public UmbracoAIPromptServiceConnector(
        IAIPromptService promptService,
        IAIProfileService profileService,
        UmbracoAIDeploySettingsAccessor settingsAccessor,
        IUserGroupService userGroupService)
        : this(
            profileService,
            settingsAccessor,
            userGroupService,
            StaticServiceProvider.Instance.GetRequiredService<IAIPromptUnrestrictedReader>(),
            StaticServiceProvider.Instance.GetRequiredService<IAIPromptUnrestrictedWriter>())
    {
    }

    // Deploy runs with no signed-in user, so export and import read prompts through the unrestricted
    // reader: the per-user filter on IAIPromptService would hide limited prompts. The reader is internal,
    // so the public constructor above resolves it rather than taking it. Import saves through the unrestricted
    // writer for the same reason: the user group rule must not depend on who started the import.
    internal UmbracoAIPromptServiceConnector(
        IAIProfileService profileService,
        UmbracoAIDeploySettingsAccessor settingsAccessor,
        IUserGroupService userGroupService,
        IAIPromptUnrestrictedReader promptReader,
        IAIPromptUnrestrictedWriter promptWriter)
        : base(profileService, settingsAccessor)
    {
        _promptReader = promptReader;
        _promptWriter = promptWriter;
        _userGroupService = userGroupService;
    }

    /// <inheritdoc />
    protected override string[] ValidOpenSelectors => ["this", "this-and-descendants", "descendants"];

    /// <inheritdoc />
    protected override string OpenUdiName => "All Umbraco AI Prompts";

    /// <inheritdoc />
    public override string UdiEntityType => UmbracoAIPromptConstants.UdiEntityType.Prompt;

    /// <inheritdoc />
    public override Task<AIPrompt?> GetEntityAsync(Guid id, CancellationToken cancellationToken = default)
        => _promptReader.GetPromptUnrestrictedAsync(id, cancellationToken);

    /// <inheritdoc />
    public override async IAsyncEnumerable<AIPrompt> GetEntitiesAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var prompts = await _promptReader.GetPromptsUnrestrictedAsync(cancellationToken);
        foreach (var prompt in prompts)
        {
            yield return prompt;
        }
    }

    /// <inheritdoc />
    public override string GetEntityName(AIPrompt entity)
        => entity.Name;

    /// <inheritdoc />
    public override async Task<AIPromptArtifact?> GetArtifactAsync(
        GuidUdi udi,
        AIPrompt? entity,
        CancellationToken cancellationToken = default)
    {
        if (entity == null) return null;

        var dependencies = new ArtifactDependencyCollection();

        // Use base class helper for optional profile dependency
        var profileUdi = AddProfileDependency(entity.ProfileId, dependencies);

        // Add context dependencies
        foreach (var contextId in entity.ContextIds)
        {
            var contextUdi = new GuidUdi(UmbracoAIConstants.UdiEntityType.Context, contextId);
            dependencies.Add(new UmbracoAIArtifactDependency(contextUdi, ArtifactDependencyMode.Match));
        }

        // Add guardrail dependencies
        foreach (var guardrailId in entity.GuardrailIds)
        {
            var guardrailUdi = new GuidUdi(UmbracoAIConstants.UdiEntityType.Guardrail, guardrailId);
            dependencies.Add(new UmbracoAIArtifactDependency(guardrailUdi, ArtifactDependencyMode.Match));
        }

        var artifact = new AIPromptArtifact(udi, dependencies)
        {
            Alias = entity.Alias,
            Name = entity.Name,
            Description = entity.Description,
            Instructions = entity.Instructions,
            ProfileUdi = profileUdi,
            ContextIds = entity.ContextIds.ToList(),
            KnowledgeSetIds = entity.KnowledgeSetIds.ToList(),
            GuardrailIds = entity.GuardrailIds.ToList(),
            AllowedUserGroups = await UmbracoAIUserGroupMapper.GetAliasesAsync(_userGroupService, entity.AllowedUserGroupIds),
            Tags = entity.Tags.ToList(),
            IsActive = entity.IsActive,
            IncludeEntityContext = entity.IncludeEntityContext,
            IncludePersonalContext = entity.IncludePersonalContext,
            OptionCount = entity.OptionCount,
            Scope = entity.Scope != null ? JsonSerializer.SerializeToElement(entity.Scope) : null
        };

        return artifact;
    }

    /// <inheritdoc />
    public override async Task ProcessAsync(
        ArtifactDeployState<AIPromptArtifact, AIPrompt> state,
        IDeployContext context,
        int pass,
        CancellationToken cancellationToken = default)
    {
        state.NextPass = GetNextPass(pass);

        switch (pass)
        {
            case 3:
                await Pass3Async(state, context, cancellationToken);
                break;
        }
    }

    private async Task Pass3Async(
        ArtifactDeployState<AIPromptArtifact, AIPrompt> state,
        IDeployContext context,
        CancellationToken cancellationToken)
    {
        var artifact = state.Artifact;

        // Resolve optional profile dependency
        var profileId = await ResolveProfileIdAsync(artifact.ProfileUdi, cancellationToken);

        // Deserialize Scope from JsonElement
        AIPromptScope? scope = null;
        if (artifact.Scope.HasValue)
        {
            scope = artifact.Scope.Value.Deserialize<AIPromptScope>();
        }

        // Resolve the allowed user groups before anything is saved, so a missing group fails the import
        var allowedUserGroupIds = await UmbracoAIUserGroupMapper.GetTargetKeysAsync(_userGroupService, artifact.AllowedUserGroups, "prompt", artifact.Alias);

        // Get or create prompt entity
        var prompt = state.Entity
            ?? new AIPrompt(artifact.Udi.Guid)
            {
                Alias = artifact.Alias!,
                Name = artifact.Name,
                Instructions = artifact.Instructions,
            };

        // Update properties from artifact
        prompt.Alias = artifact.Alias!;
        prompt.Name = artifact.Name;
        prompt.Description = artifact.Description;
        prompt.ProfileId = profileId;
        prompt.Instructions = artifact.Instructions;
        prompt.ContextIds = artifact.ContextIds.ToList();
        prompt.KnowledgeSetIds = artifact.KnowledgeSetIds?.ToList() ?? [];
        prompt.GuardrailIds = artifact.GuardrailIds.ToList();
        prompt.AllowedUserGroupIds = allowedUserGroupIds;
        prompt.Tags = artifact.Tags.ToList();
        prompt.IsActive = artifact.IsActive;
        prompt.IncludeEntityContext = artifact.IncludeEntityContext;
        prompt.IncludePersonalContext = artifact.IncludePersonalContext;
        prompt.OptionCount = artifact.OptionCount;
        prompt.Scope = scope;

        state.Entity = await _promptWriter.SavePromptUnrestrictedAsync(prompt, cancellationToken);
    }
}
