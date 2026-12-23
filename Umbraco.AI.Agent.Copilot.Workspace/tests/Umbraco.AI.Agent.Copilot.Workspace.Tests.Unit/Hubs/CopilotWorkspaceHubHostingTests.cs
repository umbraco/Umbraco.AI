using System.Net;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Moq;

using OpenIddict.Validation.AspNetCore;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Configuration;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.ApplicationBuilder;
using Umbraco.Cms.Web.Common.Authorization;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

// A real server with our registration, route mapping, hub attributes and section policy. Faked: the
// token (the bearer value is the user key), the CMS's BackOfficeAccess policy, and the users and chats.
public sealed class CopilotWorkspaceHubHostingTests : IAsyncLifetime
{
    private const char RecordSeparator = '\u001e';

    private readonly HubFixture _fixture = new();
    private readonly Guid _chat = Guid.NewGuid();
    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(30));
    private readonly List<WebSocket> _sockets = [];
    private WebApplication _app = null!;
    private IServiceCollection _services = null!;

    private static string Path => CopilotWorkspaceHubRoutes.Path;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        var services = _services = builder.Services;
        var umbraco = new Mock<IUmbracoBuilder>();
        umbraco.Setup(b => b.Services).Returns(services);
        umbraco.Setup(b => b.Config).Returns(new ConfigurationBuilder().Build());
        umbraco.Object.AddUmbracoAICopilotWorkspaceWeb();

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, FakeTokenHandler>(
                OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme, null);
        services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationPolicies.BackOfficeAccess, policy => policy
                .AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());

        var helper = new Mock<IAuthorizationHelper>();
        helper.Setup(h => h.TryGetUmbracoUser(It.IsAny<System.Security.Principal.IPrincipal>(), out It.Ref<IUser?>.IsAny))
            .Returns(new TryGetUser((System.Security.Principal.IPrincipal principal, out IUser? user) =>
            {
                user = Guid.TryParse(((ClaimsPrincipal)principal).FindFirstValue("sub"), out var key)
                    ? _fixture.User(key)
                    : null;
                return user is not null;
            }));

        var runtime = new Mock<IRuntimeState>();
        runtime.Setup(r => r.Level).Returns(RuntimeLevel.Run);

        services.Configure<SecuritySettings>(o => o.BackOfficeHost = new Uri(BackOfficeHost));
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedProto;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
        });
        services.AddSingleton(Mock.Of<IAIMemoryService>());

        services.AddSingleton(helper.Object);
        services.AddSingleton(runtime.Object);
        services.AddSingleton(_fixture.Users.Object);
        services.AddSingleton(Mock.Of<IUserIdKeyResolver>());
        services.AddScoped(_ => _fixture.Access.Object);

        _app = builder.Build();
        _app.UseForwardedHeaders();
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseAuthorization();

        foreach (var filter in _app.Services.GetRequiredService<IOptions<UmbracoPipelineOptions>>().Value.PipelineFilters
                     .Where(f => f.Name == nameof(CopilotWorkspaceHubRoutes)))
        {
            filter.OnPostMapEndpoints(_app);
        }

        await _app.StartAsync();
    }

    public async Task DisposeAsync()
    {
        // An open socket would hold the server's shutdown back.
        _sockets.ForEach(socket => socket.Dispose());
        await _app.DisposeAsync();
        _timeout.Dispose();
    }

    private delegate bool TryGetUser(System.Security.Principal.IPrincipal principal, out IUser? user);

    private Guid Member()
    {
        var key = _fixture.AddUser();
        _fixture.Grant(_chat, key, Level.Collaborator);
        return key;
    }

    private Task<HttpResponseMessage> NegotiateAsync(string? token)
        => _app.GetTestClient().PostAsync(
            $"{Path}/negotiate?negotiateVersion=1" + (token is null ? "" : $"&access_token={token}"),
            null,
            _timeout.Token);

    private Task<WebSocket> OpenSocketAsync(string? token)
        => _app.GetTestServer().CreateWebSocketClient().ConnectAsync(
            new Uri($"ws://localhost{Path}" + (token is null ? "" : $"?access_token={token}")),
            _timeout.Token);

    private async Task<HubClient> ConnectAsync(string token)
    {
        var socket = await OpenSocketAsync(token);
        _sockets.Add(socket);
        var client = new HubClient(socket, _timeout.Token);
        await client.SendAsync(new { protocol = "json", version = 1 });
        await client.ReceiveAsync();
        return client;
    }

    private CopilotWorkspaceHubConnections Connections
        => _app.Services.GetRequiredService<CopilotWorkspaceHubConnections>();

    // Control characters are what JSON escapes longest: six bytes each.
    [Fact]
    public async Task AQueuedMessageOfTheLongestTextFits_HoweverItIsEscaped()
    {
        var client = await ConnectAsync(Member().ToString());

        var completion = await client.CompleteAsync(
            "Queue", _chat, new { id = Guid.NewGuid(), content = new string('\u0001', 16_000) });

        completion.TryGetProperty("error", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task AMessageFarOverTheLimitClosesTheConnection()
    {
        var client = await ConnectAsync(Member().ToString());

        var completion = await client.CompleteAsync(
            "Queue", _chat, new { id = Guid.NewGuid(), content = new string('a', 140_000) });

        completion.GetProperty("type").GetInt32().ShouldBe(7);
    }

    [Fact]
    public async Task WatchReturnsTheStateOfTheChat_AndIgnoresWhatAClientSaysAboutTheSender()
    {
        var member = Member();
        var client = await ConnectAsync(member.ToString());
        await client.CompleteAsync(
            "Queue", _chat, new { id = Guid.NewGuid(), content = "Hello", senderUserKey = Guid.NewGuid(), senderName = "Mallory" });

        var state = (await client.CompleteAsync("Watch", _chat)).GetProperty("result");

        state.GetProperty("queue")[0].GetProperty("senderUserKey").GetGuid().ShouldBe(member);
    }

    [Fact]
    public async Task NegotiateWithoutAUserIsRefused()
        => (await NegotiateAsync(null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task NegotiateWithoutTheSectionIsRefused()
        => (await NegotiateAsync(_fixture.AddUser(section: false).ToString())).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);

    [Fact]
    public async Task NegotiateWithTheSectionSucceeds()
        => (await NegotiateAsync(Member().ToString())).StatusCode.ShouldBe(HttpStatusCode.OK);

    [Fact]
    public async Task AWebSocketWithoutAUserIsRefused()
    {
        var error = await Should.ThrowAsync<InvalidOperationException>(() => OpenSocketAsync(null));

        error.Message.ShouldContain("401");
    }

    [Fact]
    public async Task AWebSocketWithoutTheSectionIsRefused()
    {
        var token = _fixture.AddUser(section: false).ToString();

        var error = await Should.ThrowAsync<InvalidOperationException>(() => OpenSocketAsync(token));

        error.Message.ShouldContain("403");
    }

    private const string BackOfficeHost = "http://localhost:5173";

    private Task<HttpResponseMessage> NegotiateFromAsync(string origin, params (string Name, string Value)[] headers)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post, $"{Path}/negotiate?negotiateVersion=1&access_token={Member()}");
        request.Headers.Add("Origin", origin);
        foreach (var (name, value) in headers)
        {
            request.Headers.Add(name, value);
        }

        return _app.GetTestClient().SendAsync(request, _timeout.Token);
    }

    private Task<WebSocket> OpenSocketFromAsync(string origin)
    {
        var client = _app.GetTestServer().CreateWebSocketClient();
        client.ConfigureRequest = request => request.Headers.Origin = origin;
        return client.ConnectAsync(new Uri($"ws://localhost{Path}?access_token={Member()}"), _timeout.Token);
    }

    [Theory]
    [InlineData("http://localhost")]
    [InlineData(BackOfficeHost)]
    public async Task TheSitesOwnOriginAndTheBackOfficeHostMayConnect(string origin)
    {
        (await NegotiateFromAsync(origin)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var socket = await OpenSocketFromAsync(origin);
        socket.State.ShouldBe(WebSocketState.Open);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("null")]
    public async Task AnotherOriginIsRefusedOnNegotiateAndConnect(string origin)
    {
        (await NegotiateFromAsync(origin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var error = await Should.ThrowAsync<InvalidOperationException>(() => OpenSocketFromAsync(origin));
        error.Message.ShouldContain("403");
    }

    [Fact]
    public async Task BehindAProxy_TheForwardedHostIsTheSitesOwn()
        => (await NegotiateFromAsync(
                "https://public.example", ("X-Forwarded-Host", "public.example"), ("X-Forwarded-Proto", "https")))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

    [Fact]
    public void RemovingSomeoneIsPublishedToTheHub()
        => _app.Services.GetServices<INotificationHandler<AIConversationMembersChangedNotification>>()
            .ShouldContain(h => h is CopilotWorkspaceHubListHandler);

    [Fact]
    public void MovesAndProjectSavesAreHeardByTheHub()
    {
        _app.Services.GetServices<INotificationHandler<AIProjectSavedNotification>>()
            .ShouldContain(h => h is CopilotWorkspaceHubListHandler);

        // Its dependencies aren't registered here, so the registration itself is read.
        _services.ShouldContain(d =>
            d.ServiceType == typeof(INotificationAsyncHandler<AIConversationSavingNotification>)
            && d.ImplementationType == typeof(CopilotWorkspaceHubAudienceHandler));
    }

    [Fact]
    public async Task ADisabledUserIsDisconnected()
    {
        var client = await ConnectAsync(_fixture.AddUser(lockedOut: true).ToString());

        (await client.IsClosedAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task AMemberCanWatch()
    {
        var client = await ConnectAsync(Member().ToString());

        (await client.InvokeAsync("Watch", _chat)).ShouldBeNull();
    }

    [Fact]
    public async Task ARefusedWatchSaysOnlyTheFixedMessage()
    {
        var client = await ConnectAsync(_fixture.AddUser().ToString());

        (await client.InvokeAsync("Watch", _chat)).ShouldNotBeNull().ShouldEndWith(CopilotWorkspaceHub.RefusedMessage);
    }

    [Fact]
    public async Task TypingReachesAnotherMemberWatching()
    {
        var sender = Member();
        var watcher = await ConnectAsync(Member().ToString());
        await watcher.InvokeAsync("Watch", _chat);
        var client = await ConnectAsync(sender.ToString());

        await client.InvokeAsync("Typing", _chat);

        var message = await watcher.ReceiveAsync();
        (message.GetProperty("target").GetString(), message.GetProperty("arguments")[0].GetProperty("userKey").GetGuid())
            .ShouldBe(("typing", sender));
    }

    [Fact]
    public async Task DisconnectingEmptiesTheMap()
    {
        var client = await ConnectAsync(Member().ToString());
        await client.InvokeAsync("Watch", _chat);

        await client.CloseAsync();

        // The server notices the close on its own time.
        SpinWait.SpinUntil(() => Connections.GetWatchers(_chat).Count == 0, TimeSpan.FromSeconds(5)).ShouldBeTrue();
    }

    [Fact]
    public async Task SigningOutClosesTheConnection()
    {
        var user = Member();
        var client = await ConnectAsync(user.ToString());
        await client.InvokeAsync("Watch", _chat);

        Connections.AbortUser(user);

        (await client.IsClosedAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task AConnectionEndsWhenItsTokenExpires()
    {
        var client = await ConnectAsync(Member() + FakeTokenHandler.ShortLived);

        (await client.IsClosedAsync()).ShouldBeTrue();
    }

    private sealed class HubClient(WebSocket socket, CancellationToken cancellationToken)
    {
        private readonly Queue<string> _records = new();
        private int _invocations;

        public Task SendAsync(object message)
            => socket.SendAsync(
                Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message) + RecordSeparator),
                WebSocketMessageType.Text,
                true,
                cancellationToken);

        // The next message that isn't a ping.
        public async Task<JsonElement> ReceiveAsync()
        {
            while (true)
            {
                while (_records.TryDequeue(out var record))
                {
                    var message = JsonDocument.Parse(record).RootElement;
                    if (!message.TryGetProperty("type", out var type) || type.GetInt32() != 6)
                    {
                        return message;
                    }
                }

                // A large message comes in several parts.
                using var received = new MemoryStream();
                var buffer = new byte[8192];
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return JsonDocument.Parse("""{"type":7}""").RootElement;
                    }

                    received.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                foreach (var record in Encoding.UTF8.GetString(received.ToArray())
                             .Split(RecordSeparator, StringSplitOptions.RemoveEmptyEntries))
                {
                    _records.Enqueue(record);
                }
            }
        }

        // The error the invocation completed with, or null.
        public async Task<string?> InvokeAsync(string target, Guid argument)
        {
            var id = (++_invocations).ToString();
            await SendAsync(new { type = 1, invocationId = id, target, arguments = new[] { argument } });
            var message = await ReceiveAsync();
            message.GetProperty("invocationId").GetString().ShouldBe(id);
            return message.TryGetProperty("error", out var error) ? error.GetString() : null;
        }

        public async Task<bool> IsClosedAsync()
        {
            try
            {
                return (await ReceiveAsync()).GetProperty("type").GetInt32() == 7;
            }
            catch (Exception ex) when (ex is WebSocketException or IOException)
            {
                return true;
            }
        }

        // The completion of an invocation, past anything the server pushes first.
        public async Task<JsonElement> CompleteAsync(string target, params object[] arguments)
        {
            var id = (++_invocations).ToString();
            await SendAsync(new { type = 1, invocationId = id, target, arguments });
            while (true)
            {
                var message = await ReceiveAsync();
                var type = message.GetProperty("type").GetInt32();
                if (type == 7 || (type == 3 && message.GetProperty("invocationId").GetString() == id))
                {
                    return message;
                }
            }
        }

        public Task CloseAsync() => socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, cancellationToken);
    }

    private sealed class FakeTokenHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string ShortLived = ".short";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string token = Request.Query["access_token"].ToString();
            if (token.Length == 0)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var properties = new AuthenticationProperties();
            if (token.EndsWith(ShortLived, StringComparison.Ordinal))
            {
                token = token[..^ShortLived.Length];
                properties.ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(2);
            }

            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", token)], Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, properties, Scheme.Name)));
        }
    }
}
