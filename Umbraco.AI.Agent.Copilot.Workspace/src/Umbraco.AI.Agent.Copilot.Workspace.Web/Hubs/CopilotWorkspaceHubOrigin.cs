using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

using Umbraco.Cms.Core.Configuration.Models;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Refuses a hub request made by another site's page. A browser sends the backoffice token cookie with such a
/// request from a sibling subdomain, and says who asked in the <c>Origin</c> header.
/// </summary>
/// <remarks>
/// Allowed: no <c>Origin</c> (not a browser page; the token is still needed), the request's own host, and
/// <c>Umbraco:CMS:Security:BackOfficeHost</c>. A site behind a proxy needs its forwarded headers handled, or
/// that setting.
/// </remarks>
internal sealed class CopilotWorkspaceHubOriginRequirement : IAuthorizationRequirement
{
    internal const string PolicyName = "CopilotWorkspaceHubOrigin";
}

/// <summary>Checks <see cref="CopilotWorkspaceHubOriginRequirement"/>.</summary>
internal sealed class CopilotWorkspaceHubOriginHandler : AuthorizationHandler<CopilotWorkspaceHubOriginRequirement>
{
    private readonly IOptionsMonitor<SecuritySettings> _securitySettings;

    public CopilotWorkspaceHubOriginHandler(IOptionsMonitor<SecuritySettings> securitySettings)
        => _securitySettings = securitySettings;

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        CopilotWorkspaceHubOriginRequirement requirement)
    {
        if (context.Resource is HttpContext httpContext && IsAllowed(httpContext.Request))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }

    private bool IsAllowed(HttpRequest request)
    {
        var header = request.Headers.Origin;
        if (header.Count == 0)
        {
            return true;
        }

        if (header.Count > 1
            || !Uri.TryCreate(header[0], UriKind.Absolute, out var origin)
            || (origin.Scheme != Uri.UriSchemeHttp && origin.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        if (_securitySettings.CurrentValue.BackOfficeHost is { } backOfficeHost && IsSame(origin, backOfficeHost))
        {
            return true;
        }

        // An http page may not reach an https site. The other way round is a proxy that ends TLS.
        if (request.IsHttps && origin.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        return Uri.TryCreate($"{origin.Scheme}://{request.Host.Value}", UriKind.Absolute, out var own)
               && IsSame(origin, own);
    }

    private static bool IsSame(Uri left, Uri right)
        => left.Scheme == right.Scheme
           && left.Port == right.Port
           && left.IdnHost.Equals(right.IdnHost, StringComparison.OrdinalIgnoreCase);
}
