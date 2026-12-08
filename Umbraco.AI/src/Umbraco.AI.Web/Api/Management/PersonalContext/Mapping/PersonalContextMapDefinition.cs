using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Web.Api.Management.Context.Models;
using Umbraco.AI.Web.Api.Management.PersonalContext.Models;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Web.Api.Management.PersonalContext.Mapping;

/// <summary>
/// Map definitions for personal context models. Resources reuse the Context resource maps.
/// </summary>
public class PersonalContextMapDefinition : IMapDefinition
{
    /// <inheritdoc />
    public void DefineMaps(IUmbracoMapper mapper)
        => mapper.Define<AIPersonalContext, PersonalContextResponseModel>(
            (_, _) => new PersonalContextResponseModel(),
            MapToResponse);

    // PersonalContextEnabled is a site setting, set by the controller.
    // Umbraco.Code.MapAll -PersonalContextEnabled
    private static void MapToResponse(AIPersonalContext source, PersonalContextResponseModel target, MapperContext context)
    {
        target.ContextIds = source.ContextIds.ToList();
        target.Resources = source.Resources.Select(r => context.Map<ContextResourceModel>(r)!).ToList();
    }
}
