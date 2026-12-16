using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Models;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Mapping;

/// <summary>
/// UmbracoMapper definitions for memory models.
/// </summary>
internal class MemoryMapDefinition : IMapDefinition
{
    /// <inheritdoc />
    public void DefineMaps(IUmbracoMapper mapper)
        => mapper.Define<AIMemory, MemoryResponseModel>((_, _) => new MemoryResponseModel(), MapToResponse);

    // CreatedBy needs a user lookup and CanEdit a resolver check, so the controller base sets them.
    // Umbraco.Code.MapAll -CreatedBy -CanEdit
    private static void MapToResponse(AIMemory source, MemoryResponseModel target, MapperContext context)
    {
        target.Id = source.Id;
        target.Text = source.Text;
        target.SpaceType = source.SpaceType;
        target.SpaceKey = source.SpaceKey;
        target.AgentId = source.AgentId;
        target.Kind = source.Kind.ToString().ToLowerInvariant();
        target.Status = source.Status.ToString().ToLowerInvariant();
        target.ExpiresAt = AsUtc(source.ExpiresAt);
        target.HoldReason = source.HoldReason;
        target.DateCreated = DateTime.SpecifyKind(source.DateCreated, DateTimeKind.Utc);
        target.DateModified = DateTime.SpecifyKind(source.DateModified, DateTimeKind.Utc);
    }

    // Stored dates are UTC, but the database hands them back without a kind.
    private static DateTime? AsUtc(DateTime? value)
        => value is { } date ? DateTime.SpecifyKind(date, DateTimeKind.Utc) : null;
}
