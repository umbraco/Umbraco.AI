using System.Text.Json;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.PersonalContext;

namespace Umbraco.AI.Persistence.PersonalContext;

/// <summary>
/// Maps between <see cref="AIPersonalContext"/> and its entities. Encrypts and decrypts resource
/// settings the same way <c>AIContextFactory</c> does.
/// </summary>
internal sealed class AIPersonalContextFactory
{
    private readonly IAIEditableModelSerializer _serializer;
    private readonly AIContextResourceTypeCollection _resourceTypes;

    public AIPersonalContextFactory(
        IAIEditableModelSerializer serializer,
        AIContextResourceTypeCollection resourceTypes)
    {
        _serializer = serializer;
        _resourceTypes = resourceTypes;
    }

    public AIPersonalContext BuildDomain(AIPersonalContextEntity entity) => new()
    {
        UserKey = entity.UserKey,
        ContextIds = DeserializeContextIds(entity.ContextIds),
        Resources = entity.Resources
            .OrderBy(r => r.SortOrder)
            .Select(BuildResourceDomain)
            .ToList(),
        DateModified = entity.DateModified,
    };

    public AIPersonalContextEntity BuildEntity(AIPersonalContext personalContext) => new()
    {
        UserKey = personalContext.UserKey,
        ContextIds = JsonSerializer.Serialize(personalContext.ContextIds),
        DateModified = personalContext.DateModified,
        Resources = personalContext.Resources
            .Select(r => BuildResourceEntity(r, personalContext.UserKey))
            .ToList(),
    };

    public void UpdateEntity(AIPersonalContextEntity entity, AIPersonalContext personalContext)
    {
        entity.ContextIds = JsonSerializer.Serialize(personalContext.ContextIds);
        entity.DateModified = personalContext.DateModified;
    }

    public AIPersonalContextResourceEntity BuildResourceEntity(AIContextResource resource, Guid userKey) => new()
    {
        Id = resource.Id,
        UserKey = userKey,
        ResourceTypeId = resource.ResourceTypeId,
        Name = resource.Name,
        Description = resource.Description,
        SortOrder = resource.SortOrder,
        Settings = SerializeSettings(resource),
        InjectionMode = (int)resource.InjectionMode,
    };

    public void UpdateResourceEntity(AIPersonalContextResourceEntity entity, AIContextResource resource)
    {
        entity.ResourceTypeId = resource.ResourceTypeId;
        entity.Name = resource.Name;
        entity.Description = resource.Description;
        entity.SortOrder = resource.SortOrder;
        entity.Settings = SerializeSettings(resource);
        entity.InjectionMode = (int)resource.InjectionMode;
    }

    private AIContextResource BuildResourceDomain(AIPersonalContextResourceEntity entity) => new()
    {
        Id = entity.Id,
        ResourceTypeId = entity.ResourceTypeId,
        Name = entity.Name,
        Description = entity.Description,
        SortOrder = entity.SortOrder,
        // The serializer decrypts sensitive fields; typed deserialization happens at the resource-type layer.
        Settings = _serializer.Deserialize(entity.Settings),
        InjectionMode = (AIContextResourceInjectionMode)entity.InjectionMode,
    };

    private string SerializeSettings(AIContextResource resource)
    {
        if (resource.Settings is null)
        {
            return string.Empty;
        }

        AIEditableModelSchema? schema = _resourceTypes.GetById(resource.ResourceTypeId)?.GetSettingsSchema();
        return _serializer.Serialize(resource.Settings, schema) ?? string.Empty;
    }

    /// <summary>
    /// Reads the stored context id list.
    /// </summary>
    public List<Guid> ReadContextIds(string? json) => DeserializeContextIds(json).ToList();

    /// <summary>
    /// Writes a context id list in the stored form.
    /// </summary>
    public string WriteContextIds(IEnumerable<Guid> ids) => JsonSerializer.Serialize(ids);

    private static IList<Guid> DeserializeContextIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<Guid>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
