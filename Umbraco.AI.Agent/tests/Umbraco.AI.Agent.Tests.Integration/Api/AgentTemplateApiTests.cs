using System.Net;
using System.Text;
using System.Text.Json.Nodes;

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
