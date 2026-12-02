using System.Text.Json;

using Umbraco.AI.Agent.Core.Agents;

namespace Umbraco.AI.Agent.Persistence.Agents;

/// <summary>
/// Factory for converting between <see cref="AIAgent"/> domain model and <see cref="AIAgentEntity"/>.
/// </summary>
internal static class AIAgentEntityFactory
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>
    /// Builds a domain model from an entity.
    /// </summary>
    public static Core.Agents.AIAgent BuildDomain(AIAgentEntity entity)
    {
        var agentType = (AIAgentType)entity.AgentType;

        return new Core.Agents.AIAgent
        {
            Id = entity.Id,
            Alias = entity.Alias,
            Name = entity.Name,
            Description = entity.Description,
            AgentType = agentType,
            Config = AIAgentConfigSerializer.Deserialize(agentType, entity.Config),
            TemplateId = entity.TemplateId,
            ProfileId = entity.ProfileId,
            GuardrailIds = DeserializeGuidList(entity.GuardrailIds),
            SurfaceIds = DeserializeSurfaceIds(entity.SurfaceIds),
            AllowedUserGroupIds = DeserializeGuidList(entity.AllowedUserGroupIds),
            Scope = DeserializeScope(entity.Scope),
            StarterPrompts = DeserializeStarterPrompts(entity.StarterPrompts),
            IsActive = entity.IsActive,
            DateCreated = entity.DateCreated,
            DateModified = entity.DateModified,
            CreatedByUserId = entity.CreatedByUserId,
            ModifiedByUserId = entity.ModifiedByUserId,
            Version = entity.Version
        };
    }

    /// <summary>
    /// Builds an entity from a domain model.
    /// </summary>
    public static AIAgentEntity BuildEntity(Core.Agents.AIAgent aiAgent)
    {
        return new AIAgentEntity
        {
            Id = aiAgent.Id,
            Alias = aiAgent.Alias,
            Name = aiAgent.Name,
            Description = aiAgent.Description,
            AgentType = (int)aiAgent.AgentType,
            Config = AIAgentConfigSerializer.Serialize(aiAgent.Config),
            TemplateId = aiAgent.TemplateId,
            ProfileId = aiAgent.ProfileId,
            GuardrailIds = SerializeGuidList(aiAgent.GuardrailIds),
            SurfaceIds = SerializeSurfaceIds(aiAgent.SurfaceIds),
            AllowedUserGroupIds = SerializeGuidList(aiAgent.AllowedUserGroupIds),
            Scope = SerializeScope(aiAgent.Scope),
            StarterPrompts = SerializeStarterPrompts(aiAgent.StarterPrompts),
            IsActive = aiAgent.IsActive,
            DateCreated = aiAgent.DateCreated,
            DateModified = aiAgent.DateModified,
            CreatedByUserId = aiAgent.CreatedByUserId,
            ModifiedByUserId = aiAgent.ModifiedByUserId,
            Version = aiAgent.Version
        };
    }

    /// <summary>
    /// Updates an existing entity from a domain model.
    /// </summary>
    public static void UpdateEntity(AIAgentEntity entity, Core.Agents.AIAgent aiAgent)
    {
        entity.Alias = aiAgent.Alias;
        entity.Name = aiAgent.Name;
        entity.Description = aiAgent.Description;
        // AgentType is intentionally not updated (immutable after creation)
        entity.Config = AIAgentConfigSerializer.Serialize(aiAgent.Config);
        // The service guards changes; detach, rollback and Deploy import change it through here.
        entity.TemplateId = aiAgent.TemplateId;
        entity.ProfileId = aiAgent.ProfileId;
        entity.GuardrailIds = SerializeGuidList(aiAgent.GuardrailIds);
        entity.SurfaceIds = SerializeSurfaceIds(aiAgent.SurfaceIds);
        entity.AllowedUserGroupIds = SerializeGuidList(aiAgent.AllowedUserGroupIds);
        entity.Scope = SerializeScope(aiAgent.Scope);
        entity.StarterPrompts = SerializeStarterPrompts(aiAgent.StarterPrompts);
        entity.IsActive = aiAgent.IsActive;
        entity.DateModified = aiAgent.DateModified;
        entity.ModifiedByUserId = aiAgent.ModifiedByUserId;
        entity.Version = aiAgent.Version;
        // DateCreated and CreatedByUserId are intentionally not updated
    }

    private static string? SerializeGuidList(IReadOnlyList<Guid> ids)
    {
        if (ids.Count == 0)
        {
            return null;
        }

        return JsonSerializer.Serialize(ids, JsonOptions);
    }

    private static IReadOnlyList<Guid> DeserializeGuidList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<Guid>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static string? SerializeSurfaceIds(IReadOnlyList<string> surfaceIds)
    {
        if (surfaceIds.Count == 0)
        {
            return null;
        }

        return JsonSerializer.Serialize(surfaceIds, JsonOptions);
    }

    private static IReadOnlyList<string> DeserializeSurfaceIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static string? SerializeScope(AIAgentScope? scope)
    {
        if (scope is null)
        {
            return null;
        }

        return JsonSerializer.Serialize(scope, JsonOptions);
    }

    private static AIAgentScope? DeserializeScope(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AIAgentScope>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static string? SerializeStarterPrompts(IReadOnlyList<AIStarterPrompt> starterPrompts)
    {
        if (starterPrompts.Count == 0)
        {
            return null;
        }

        return JsonSerializer.Serialize(starterPrompts, JsonOptions);
    }

    private static IReadOnlyList<AIStarterPrompt> DeserializeStarterPrompts(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<AIStarterPrompt>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
