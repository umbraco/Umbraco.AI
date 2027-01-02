using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.Cms.Core.Configuration.Models;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubOriginTests
{
    private static async Task<bool> IsAllowedAsync(
        string? origin,
        string scheme = "https",
        string host = "site.example",
        string? backOfficeHost = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = scheme;
        context.Request.Host = new HostString(host);
        if (origin is not null)
        {
            context.Request.Headers.Origin = origin;
        }

        var settings = new SecuritySettings { BackOfficeHost = backOfficeHost is null ? null : new Uri(backOfficeHost) };
        var handler = new CopilotWorkspaceHubOriginHandler(
            Mock.Of<IOptionsMonitor<SecuritySettings>>(o => o.CurrentValue == settings));
        var authorization = new AuthorizationHandlerContext(
            [new CopilotWorkspaceHubOriginRequirement()], new ClaimsPrincipal(), context);

        await handler.HandleAsync(authorization);
        return authorization.HasSucceeded;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://site.example")]
    [InlineData("https://SITE.example:443")]
    public async Task NoOriginAndTheSitesOwnAreAllowed(string? origin) => (await IsAllowedAsync(origin)).ShouldBeTrue();

    [Theory]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("https://evil.example")]
    [InlineData("https://sub.site.example")]
    [InlineData("https://site.example.evil.example")]
    [InlineData("https://site.example:8443")]
    [InlineData("http://site.example")]
    [InlineData("file:///x")]
    public async Task AnyOtherOriginIsRefused(string origin) => (await IsAllowedAsync(origin)).ShouldBeFalse();

    [Fact]
    public async Task APortInTheHostMustMatch()
    {
        (await IsAllowedAsync("https://localhost:44301", host: "localhost:44301")).ShouldBeTrue();
        (await IsAllowedAsync("https://localhost:5000", host: "localhost:44301")).ShouldBeFalse();
    }

    [Fact]
    public async Task AProxyThatEndsTlsWithoutSayingSoStillWorks()
        => (await IsAllowedAsync("https://site.example", scheme: "http")).ShouldBeTrue();

    [Theory]
    [InlineData("http://localhost:5173", true)]
    [InlineData("http://localhost:5174", false)]
    [InlineData("https://localhost:5173", false)]
    public async Task TheConfiguredBackOfficeHostIsAllowed(string origin, bool allowed)
        => (await IsAllowedAsync(origin, backOfficeHost: "http://localhost:5173")).ShouldBe(allowed);
}
