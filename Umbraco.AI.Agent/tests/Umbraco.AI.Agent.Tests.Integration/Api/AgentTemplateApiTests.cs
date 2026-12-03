using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Security;

using Xunit;

using CmsSecurity = Umbraco.Cms.Core.Constants.Security;
using TestTemplate = Umbraco.AI.Agent.Tests.Integration.Api.AgentApiTestHost.TestAgentTemplate;

namespace Umbraco.AI.Agent.Tests.Integration.Api;

/// <summary>
/// Creating, updating and reading agents linked to an agent template, through the management API and a real
/// SQLite database migrated with the real migrations. The host installs one template,
/// <see cref="TestTemplate"/>.
/// </summary>
public class AgentTemplateApiTests : IAsyncLifetime
{
    private const string Agents = "/umbraco/ai/management/api/v1/agents";

    private AgentApiTestHost _host = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        _host = await AgentApiTestHost.StartAsync();
        _admin = _host.AddUser("admin", [CmsSecurity.AdminGroupKey], [AIAgentPermissions.Manage]);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task GetTemplates_ListsTheInstalledTemplatesWithTheirDefaultSurfacesAndWarnings()
    {
        var templates = (await ReadJsonAsync(await _admin.GetAsync($"{Agents}/templates"))).AsArray();

        var template = templates.ShouldHaveSingleItem()!;
        template["id"]!.GetValue<string>().ShouldBe(TestTemplate.TemplateId);
        template["name"]!.GetValue<string>().ShouldBe("Test Template");
        template["defaultSurfaceIds"]!.AsArray().Select(n => n!.GetValue<string>()).ShouldBe(["copilot"]);
        template["warnings"]!.AsArray().Select(n => n!.GetValue<string>()).ShouldBe(["Tool 'missing-tool' isn't installed."]);
    }

    [Fact]
    public async Task CreateAgent_FromTemplate_IsLinkedAndReturnsTheTemplateValues()
    {
        // Given an installed template
        // When  an agent is created from it
        var create = await _admin.PostAsync(Agents, Json(CreateBody("linked", TestTemplate.TemplateId)));
        create.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Then  it's stored with the link, and GET returns the status and the template's own values
        (await _host.Repository.GetByAliasAsync("linked")).ShouldNotBeNull().TemplateId.ShouldBe(TestTemplate.TemplateId);

        var detail = await ReadJsonAsync(await _admin.GetAsync($"{Agents}/linked"));
        detail["templateId"]!.GetValue<string>().ShouldBe(TestTemplate.TemplateId);
        detail["templateStatus"]!.GetValue<string>().ShouldBe("linked");
        detail["template"]!["instructions"]!.GetValue<string>().ShouldBe("Template instructions.");
        detail["template"]!["toolScopeIds"]!.AsArray().Select(n => n!.GetValue<string>()).ShouldBe(["content-read"]);
        detail["template"]!["starterPrompts"]![0]!["prompt"]!.GetValue<string>().ShouldBe("Template starter");
    }

    [Fact]
    public async Task CreateAgent_FromTemplate_StoresOnlyTheSitesOwnListItems()
    {
        // Given a create request that repeats the template's tool scope and knowledge set next to its own
        var body = CreateBody(
            "deduped",
            TestTemplate.TemplateId,
            toolScopeIds: ["CONTENT-READ", "search"],
            knowledgeSetIds: ["test-knowledge", "site-knowledge"]);

        // When  it's created
        (await _admin.PostAsync(Agents, Json(body))).StatusCode.ShouldBe(HttpStatusCode.Created);

        // Then  only the site's additions are stored
        var config = (AIStandardAgentConfig)(await _host.Repository.GetByAliasAsync("deduped")).ShouldNotBeNull().Config!;
        config.AllowedToolScopeIds.ShouldBe(["search"]);
        config.KnowledgeSetIds.ShouldBe(["site-knowledge"]);
    }

    [Fact]
    public async Task CreateAgent_WithUnknownTemplate_Returns400AndSavesNothing()
    {
        var response = await _admin.PostAsync(Agents, Json(CreateBody("unknown", "no-such-template")));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadJsonAsync(response))["title"]!.GetValue<string>().ShouldBe("Template not installed");
        (await _host.Repository.GetByAliasAsync("unknown")).ShouldBeNull();
    }

    [Fact]
    public async Task CreateAgent_OrchestratedFromTemplate_Returns400AndSavesNothing()
    {
        var response = await _admin.PostAsync(Agents, Json(CreateBody("orchestrated", TestTemplate.TemplateId, agentType: "orchestrated")));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _host.Repository.GetByAliasAsync("orchestrated")).ShouldBeNull();
    }

    [Fact]
    public async Task UpdateAgent_KeepsTheTemplateLink()
    {
        // Given a linked agent
        (await _admin.PostAsync(Agents, Json(CreateBody("kept", TestTemplate.TemplateId)))).StatusCode.ShouldBe(HttpStatusCode.Created);

        // When  it's updated (the update model has no templateId)
        var update = new JsonObject
        {
            ["alias"] = "kept",
            ["name"] = "Renamed",
            ["isActive"] = true,
            ["config"] = new JsonObject { ["$type"] = "standard", ["instructions"] = "Site instructions." },
        };
        (await _admin.PutAsync($"{Agents}/kept", Json(update.ToJsonString()))).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Then  it's still linked
        var stored = (await _host.Repository.GetByAliasAsync("kept")).ShouldNotBeNull();
        stored.Name.ShouldBe("Renamed");
        stored.TemplateId.ShouldBe(TestTemplate.TemplateId);
    }

    [Fact]
    public async Task GetAgent_WhoseTemplateIsNotInstalled_ReportsMissing()
    {
        // Given an agent linked to a template that isn't installed (e.g. its package was removed)
        await _host.Repository.SaveAsync(new AIAgent
        {
            Id = Guid.NewGuid(),
            Alias = "orphan",
            Name = "Orphan",
            TemplateId = "removed-template",
            Config = new AIStandardAgentConfig(),
        });

        // When  it's read, alone and in the list
        var detail = await ReadJsonAsync(await _admin.GetAsync($"{Agents}/orphan"));
        var list = await ReadJsonAsync(await _admin.GetAsync(Agents));

        // Then  both report it missing, with no template values
        detail["templateStatus"]!.GetValue<string>().ShouldBe("missing");
        detail["template"].ShouldBeNull();
        list["items"]!.AsArray().Single(i => i!["alias"]!.GetValue<string>() == "orphan")!["templateStatus"]!
            .GetValue<string>().ShouldBe("missing");
    }

    [Fact]
    public async Task GetAgent_NotLinked_ReportsNone()
    {
        (await _admin.PostAsync(Agents, Json(CreateBody("plain", templateId: null)))).StatusCode.ShouldBe(HttpStatusCode.Created);

        var detail = await ReadJsonAsync(await _admin.GetAsync($"{Agents}/plain"));

        detail["templateStatus"]!.GetValue<string>().ShouldBe("none");
        detail["templateId"].ShouldBeNull();
        detail["template"].ShouldBeNull();
    }

    public static TheoryData<string, string, string?> RunEndpoints => new()
    {
        { "POST", "run", """{ "messages": [ { "role": "user", "content": "hi" } ] }""" },
        { "POST", "stream", """{ "messages": [ { "role": "user", "content": "hi" } ] }""" },
        { "POST", "stream-agui", """{ "threadId": "t", "runId": "r", "messages": [] }""" },
        { "POST", "suggest-starters", null },
    };

    [Theory]
    [MemberData(nameof(RunEndpoints))]
    public async Task RunEndpoints_ForAnAgentWhoseTemplateIsNotInstalled_Return409(string method, string path, string? body)
    {
        // Given an agent linked to a template that isn't installed
        var id = await SeedOrphanAsync();

        foreach (var idOrAlias in new[] { "orphan", id.ToString() })
        {
            // When  it's run, streamed or asked for starter suggestions, by alias and by id
            var response = await _admin.SendAsync(new HttpRequestMessage(new HttpMethod(method), $"{Agents}/{idOrAlias}/{path}")
            {
                Content = body is null ? null : Json(body),
            });

            // Then  the response is a 409 problem, not a started stream or a 500
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict, $"{method} {path} by {idOrAlias}");
            (await ReadJsonAsync(response))["title"]!.GetValue<string>().ShouldBe("Agent template not installed");
        }
    }

    [Fact]
    public async Task SuggestStartersAvailability_ForAnAgentWhoseTemplateIsNotInstalled_IsFalse()
    {
        await SeedOrphanAsync();

        var response = await _admin.GetAsync($"{Agents}/orphan/suggest-starters/availability");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("false");
    }

    [Fact]
    public async Task ListActiveAgents_LeavesOutAgentsWhoseTemplateIsNotInstalled()
    {
        // Given an orphaned agent and a linked one whose template is installed
        await SeedOrphanAsync();
        (await _admin.PostAsync(Agents, Json(CreateBody("linked", TestTemplate.TemplateId)))).StatusCode.ShouldBe(HttpStatusCode.Created);

        // When  the active agents are listed (what Copilot reads), and when all agents are
        var active = await ReadJsonAsync(await _admin.GetAsync($"{Agents}?isActive=true"));
        var all = await ReadJsonAsync(await _admin.GetAsync(Agents));

        // Then  the orphan is only in the full list, and the totals agree with the items
        Aliases(active).ShouldBe(["linked"]);
        active["total"]!.GetValue<int>().ShouldBe(1);
        Aliases(all).ShouldBe(["linked", "orphan"], ignoreOrder: true);

        static IEnumerable<string> Aliases(JsonNode page)
            => page["items"]!.AsArray().Select(i => i!["alias"]!.GetValue<string>());
    }

    [Fact]
    public async Task CreateAgent_WithDifferentlyCasedTemplateId_StoresTheTemplatesOwnSpelling()
    {
        (await _admin.PostAsync(Agents, Json(CreateBody("cased", TestTemplate.TemplateId.ToUpperInvariant()))))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        (await _host.Repository.GetByAliasAsync("cased")).ShouldNotBeNull().TemplateId.ShouldBe(TestTemplate.TemplateId);
    }

    [Fact]
    public async Task DetachAgent_KeepsTheValuesItRanWithAndClearsTheLink()
    {
        // Given a linked agent with a tool scope of its own
        (await _admin.PostAsync(Agents, Json(CreateBody("detach-me", TestTemplate.TemplateId, toolScopeIds: ["search"]))))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        // When  it's detached
        var response = await _admin.PostAsync($"{Agents}/detach-me/detach", null);

        // Then  it holds the combined values as its own, and reads as not linked
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var stored = (await _host.Repository.GetByAliasAsync("detach-me")).ShouldNotBeNull();
        stored.TemplateId.ShouldBeNull();
        var config = (AIStandardAgentConfig)stored.Config!;
        config.Instructions.ShouldBe("Template instructions.");
        config.AllowedToolScopeIds.ShouldBe(["content-read", "search"]);
        config.KnowledgeSetIds.ShouldBe(["test-knowledge"]);
        stored.StarterPrompts.Select(p => p.Prompt).ShouldBe(["Template starter"]);

        var detail = await ReadJsonAsync(await _admin.GetAsync($"{Agents}/detach-me"));
        detail["templateStatus"]!.GetValue<string>().ShouldBe("none");

        // and the linked state was kept as a version
        _host.Versions.Verify(v => v.SaveVersionAsync(
            It.Is<AIAgent>(a => a.Alias == "detach-me" && a.TemplateId == TestTemplate.TemplateId),
            It.IsAny<Guid?>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task DetachAgent_NotLinked_Returns400()
    {
        (await _admin.PostAsync(Agents, Json(CreateBody("plain", templateId: null)))).StatusCode.ShouldBe(HttpStatusCode.Created);

        var response = await _admin.PostAsync($"{Agents}/plain/detach", null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DetachAgent_Unknown_Returns404()
        => (await _admin.PostAsync($"{Agents}/no-such-agent/detach", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Rollback_PastADetach_RestoresTheTemplateLink()
    {
        // Given an agent that was detached, with its linked state kept as version 1
        (await _admin.PostAsync(Agents, Json(CreateBody("restore-me", TestTemplate.TemplateId)))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var linked = (await _host.Repository.GetByAliasAsync("restore-me")).ShouldNotBeNull();
        _host.Versions
            .Setup(v => v.GetVersionSnapshotAsync<AIAgent>(linked.Id, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(linked);
        (await _admin.PostAsync($"{Agents}/restore-me/detach", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // When  it's rolled back to that version
        var response = await _admin.PostAsync($"/umbraco/ai/management/api/v1/versions/agent/{linked.Id}/1/rollback", null);

        // Then  it's linked again
        response.IsSuccessStatusCode.ShouldBeTrue();
        (await _host.Repository.GetByIdAsync(linked.Id)).ShouldNotBeNull().TemplateId.ShouldBe(TestTemplate.TemplateId);
    }

    private async Task<Guid> SeedOrphanAsync()
    {
        var id = Guid.NewGuid();
        await _host.Repository.SaveAsync(new AIAgent
        {
            Id = id,
            Alias = "orphan",
            Name = "Orphan",
            IsActive = true,
            SurfaceIds = ["copilot"],
            TemplateId = "removed-template",
            Config = new AIStandardAgentConfig(),
        });
        return id;
    }

    private static string CreateBody(
        string alias,
        string? templateId,
        string agentType = "standard",
        string[]? toolScopeIds = null,
        string[]? knowledgeSetIds = null)
    {
        var body = new JsonObject
        {
            ["alias"] = alias,
            ["name"] = "Created",
            ["agentType"] = agentType,
            ["templateId"] = templateId,
        };

        if (agentType == "standard")
        {
            body["config"] = new JsonObject
            {
                ["$type"] = "standard",
                ["allowedToolScopeIds"] = new JsonArray((toolScopeIds ?? []).Select(s => (JsonNode)s).ToArray()),
                ["knowledgeSetIds"] = new JsonArray((knowledgeSetIds ?? []).Select(s => (JsonNode)s).ToArray()),
            };
        }

        return body.ToJsonString();
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<JsonNode> ReadJsonAsync(HttpResponseMessage response)
        => JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
}
