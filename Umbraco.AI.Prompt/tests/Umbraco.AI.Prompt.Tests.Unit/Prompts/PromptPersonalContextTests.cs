// MEM-20 — Builders choose per prompt (AC5-AC7, AC9); MEM-19 — prompts use it (AC6, AC9, AC14 prompt half)
using System.Text.Json;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Configuration;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.InlineChat;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Security;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Core.Tests;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Versioning;
using Umbraco.AI.Prompt.Core.Configuration;
using Umbraco.AI.Prompt.Core.Context;
using Umbraco.AI.Prompt.Core.Prompts;
using Umbraco.AI.Prompt.Core.Tests;
using Umbraco.AI.Prompt.Persistence;
using Umbraco.AI.Prompt.Persistence.Prompts;
using Umbraco.AI.Prompt.Web.Api.Management.Prompt.Mapping;
using Umbraco.AI.Prompt.Web.Api.Management.Prompt.Models;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Core.Web;

using Xunit;

using CoreConstants = Umbraco.AI.Core.Constants;

namespace Umbraco.AI.Prompt.Tests.Unit.Prompts;

// Real entry points: PromptMapDefinition (create, update, response), the SQLite migrations, the version
// adapter, and a real AIPromptService.ExecutePromptAsync reading the flag from the runtime context the chat
// service sees. AC8 (the toggle) is checked by T40's live acceptance: the Prompt client has no component tests.
// AC14 (unattended test runs): PromptTestFeature marks its run, and the service puts the mark in the runtime context.
public class PromptPersonalContextTests
{
    private const string PreviousMigration = "20261124190729_UmbracoAIPrompt_AddAllowedUserGroupIds";

    private static UmbracoMapper CreateMapper()
        => new(
            new MapDefinitionCollection(() => new IMapDefinition[] { new PromptMapDefinition(Mock.Of<IShortStringHelper>()) }),
            TestCoreScopeProvider.Create(),
            NullLogger<UmbracoMapper>.Instance);

    private static AIPrompt NewPrompt() => new()
    {
        Id = Guid.NewGuid(),
        Alias = "probe",
        Name = "Probe",
        Instructions = "Do it"
    };

    private static IAIVersionableEntityAdapter NewAdapter()
        => new AIPromptVersionableEntityAdapter(Mock.Of<IAIPromptService>(), Mock.Of<IAIEntityVersionService>());

    // Runs the prompt once and returns the flag the chat service saw in the runtime context (null when absent).
    private static Task<bool?> RunAndReadFlagAsync(AIPrompt prompt)
        => RunAndReadFlagAsync(prompt, new AIPromptExecutionOptions { ValidateScope = false }, CoreConstants.ContextKeys.IncludePersonalContext);

    private static async Task<bool?> RunAndReadFlagAsync(AIPrompt prompt, AIPromptExecutionOptions options, string key)
    {
        var repository = new InMemoryAIPromptRepository();
        prompt.OptionCount = 0;
        await repository.SaveAsync(prompt);

        var scopeProvider = new AIRuntimeContextScopeProvider();
        bool? seen = null;
        var chat = new Mock<IAIChatService>();
        chat.Setup(x => x.GetChatResponseAsync(
                It.IsAny<Action<AIChatBuilder>>(),
                It.IsAny<IEnumerable<ChatMessage>>(),
                It.IsAny<CancellationToken>()))
            .Callback(() => seen = scopeProvider.Context?.GetValue<bool?>(key))
            .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));

        var functionFactory = new Mock<IAIFunctionFactory>();
        functionFactory.Setup(x => x.Create(It.IsAny<IEnumerable<IAITool>>())).Returns([]);

        var service = new AIPromptService(
            repository,
            Mock.Of<IAIEntityVersionService>(),
            chat.Object,
            Mock.Of<IAIPromptTemplateService>(),
            Mock.Of<IServiceScopeFactory>(),
            new AIToolCollection(() => []),
            functionFactory.Object,
            scopeProvider,
            new AIRuntimeContextContributorCollection(() => []),
            Mock.Of<IEventAggregator>(),
            Mock.Of<IAIPromptPropertyValueSchemaResolver>(),
            new AISimplifiedPropertyValueTransformerCollection(() => []),
            NullLogger<AIPromptService>.Instance,
            new AIPermissionService(Mock.Of<IBackOfficeSecurityAccessor>()));

        await service.ExecutePromptAsync(
            prompt.Id,
            new AIPromptExecutionRequest { EntityId = Guid.NewGuid(), EntityType = "document", PropertyAlias = "title", ContentTypeAlias = "homePage" },
            options);

        return seen;
    }

    #region Happy path

    public class GivenANewPrompt
    {
        private readonly AIPrompt _mapped;
        private readonly AIPrompt _persisted;

        public GivenANewPrompt()
        {
            _mapped = CreateMapper().Map<AIPrompt>(new CreatePromptRequestModel
            {
                Alias = "new-prompt",
                Name = "New prompt",
                Instructions = "Do it"
            })!;

            _persisted = AIPromptEntityFactory.BuildDomain(AIPromptEntityFactory.BuildEntity(_mapped));
        }

        // MEM-20 AC5: saved through the create mapping without the field
        [Fact]
        public void IncludePersonalContext_IsFalse()
        {
            _mapped.IncludePersonalContext.ShouldBeFalse();
        }

        [Fact]
        public void IncludePersonalContext_IsFalseAfterTheEntityRoundTrip()
        {
            _persisted.IncludePersonalContext.ShouldBeFalse();
        }
    }

    public class GivenAPromptSavedBeforeThisRelease : IDisposable
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");
        private readonly AIPrompt _prompt;

        public GivenAPromptSavedBeforeThisRelease()
        {
            _connection.Open();
            var promptId = Guid.NewGuid();
            using (var db = CreateContext())
            {
                // Stop one migration short of the new column, then add a row the way an older install has it.
                db.GetService<IMigrator>().Migrate(PreviousMigration);
                db.Database.ExecuteSqlRaw(
                    """
                    INSERT INTO umbracoAIPrompt (Id, Alias, Name, Instructions, IsActive, IncludeEntityContext, OptionCount, DisplayMode, DateCreated, DateModified, Version)
                    VALUES ({0}, 'legacy', 'Legacy', 'Do it', 1, 1, 1, 0, '2026-01-01 00:00:00', '2026-01-01 00:00:00', 1)
                    """,
                    promptId);
                db.Database.Migrate();
            }

            using var reload = CreateContext();
            _prompt = AIPromptEntityFactory.BuildDomain(reload.Prompts.AsNoTracking().Single(e => e.Id == promptId));
        }

        public void Dispose() => _connection.Dispose();

        // MEM-20 AC6
        [Fact]
        public void AfterMigration_IsFalse()
        {
            _prompt.IncludePersonalContext.ShouldBeFalse();
        }

        private UmbracoAIPromptDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<UmbracoAIPromptDbContext>()
                .UseSqlite(_connection, x =>
                {
                    x.MigrationsAssembly("Umbraco.AI.Prompt.Persistence.Sqlite");
                    x.MigrationsHistoryTable(AIConnectionStringResolver.MigrationsHistoryTableName);
                })
                .Options;

            return new UmbracoAIPromptDbContext(options);
        }
    }

    public class GivenAnAdminWhoTurnsItOn
    {
        private readonly AIPrompt _stored;
        private readonly PromptResponseModel _response;

        public GivenAnAdminWhoTurnsItOn()
        {
            _stored = NewPrompt();
            var mapper = CreateMapper();
            mapper.Map(new UpdatePromptRequestModel
            {
                Alias = "probe",
                Name = "Probe",
                Instructions = "Do it",
                IncludePersonalContext = true
            }, _stored);
            _response = mapper.Map<PromptResponseModel>(_stored)!;
        }

        // MEM-20 AC7
        [Fact]
        public void Get_ReturnsTrue()
        {
            _response.IncludePersonalContext.ShouldBeTrue();
        }

        // MEM-20 AC9
        [Fact]
        public void NewVersion_RecordsTrue()
        {
            var adapter = NewAdapter();
            var snapshot = System.Text.Json.Nodes.JsonNode.Parse(adapter.CreateSnapshot(_stored))!.AsObject();

            snapshot["includePersonalContext"]!.GetValue<bool>().ShouldBeTrue();
        }

        [Fact]
        public void VersionDiff_ReportsTheChange()
        {
            NewAdapter().CompareVersions(NewPrompt(), _stored).ShouldContain(c => c.Path == "IncludePersonalContext");
        }

        [Fact]
        public void Rollback_RestoresTrueFromTheSnapshot()
        {
            var adapter = NewAdapter();

            var restored = (AIPrompt)adapter.RestoreFromSnapshot(adapter.CreateSnapshot(_stored))!;

            restored.IncludePersonalContext.ShouldBeTrue();
        }
    }

    public class GivenAnUpdateThatLeavesTheFieldOut
    {
        [Fact]
        public void TheStoredValueIsKept()
        {
            var stored = NewPrompt();
            stored.IncludePersonalContext = true;

            CreateMapper().Map(new UpdatePromptRequestModel { Alias = "probe", Name = "Probe", Instructions = "Do it" }, stored);

            stored.IncludePersonalContext.ShouldBeTrue();
        }
    }

    public class GivenASnapshotFromBeforeTheFeature
    {
        [Fact]
        public void Rollback_RestoresFalse()
        {
            var adapter = NewAdapter();
            var snapshot = System.Text.Json.Nodes.JsonNode.Parse(adapter.CreateSnapshot(NewPrompt()))!.AsObject();
            snapshot.Remove("includePersonalContext").ShouldBeTrue();

            var restored = (AIPrompt)adapter.RestoreFromSnapshot(snapshot.ToJsonString())!;

            restored.IncludePersonalContext.ShouldBeFalse();
        }
    }

    public class GivenAPromptWithItOn
    {
        // MEM-19 AC6
        [Fact]
        public async Task Run_SetsTheFlag()
        {
            var prompt = NewPrompt();
            prompt.IncludePersonalContext = true;

            (await RunAndReadFlagAsync(prompt)).ShouldBe(true);
        }
    }

    public class GivenTheDefaultRegistration
    {
        private readonly List<Type> _order;

        public GivenTheDefaultRegistration()
        {
            var builder = new AIContextResolverCollectionBuilder();
            builder.Append<ProfileContextResolver>()
                .Append<ContentContextResolver>()
                .Append<KnowledgeSetContextResolver>()
                .Append<PersonalContextResolver>()
                .Append<AdditionalResourcesContextResolver>();
            UmbracoBuilderExtensions.AddPromptContextResolver(builder);

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(new Mock<IAIRuntimeContextAccessor>().Object);
            services.AddSingleton(new Mock<IAIContextService>().Object);
            services.AddSingleton(new Mock<IAIProfileService>().Object);
            services.AddSingleton(new Mock<IUmbracoContextFactory>().Object);
            services.AddSingleton(new Mock<IAIPersonalContextService>().Object);
            services.AddSingleton(new Mock<IAISettingsService>().Object);
            services.AddSingleton(new Mock<IAIPromptUnrestrictedReader>().Object);
            services.AddSingleton(new AIKnowledgeSetCollection(() => []));
            builder.RegisterWith(services);

            _order = services.BuildServiceProvider().GetRequiredService<AIContextResolverCollection>()
                .Select(r => r.GetType()).ToList();
        }

        [Fact]
        public void PromptContextResolvesBeforePersonalContext()
            => _order.IndexOf(typeof(PromptContextResolver)).ShouldBeLessThan(_order.IndexOf(typeof(PersonalContextResolver)));

        [Fact]
        public void PromptContextResolvesBeforeAdditionalResources()
            => _order.IndexOf(typeof(PromptContextResolver)).ShouldBeLessThan(_order.IndexOf(typeof(AdditionalResourcesContextResolver)));
    }

    #endregion

    #region Sad path

    public class GivenAPromptWithItOff
    {
        // MEM-19 AC9
        [Fact]
        public async Task Run_DoesNotSetTheFlag()
        {
            (await RunAndReadFlagAsync(NewPrompt())).ShouldNotBe(true);
        }
    }

    public class GivenAPromptTestRunWithIncludePersonalContextOn
    {
        // MEM-19 AC14: the options the prompt service is called with mark the run unattended
        [Fact]
        public async Task Run_IsMarkedUnattended()
        {
            var promptId = Guid.NewGuid();
            AIPromptExecutionOptions? seen = null;
            var promptService = new Mock<IAIPromptService>();
            promptService
                .Setup(x => x.ExecutePromptAsync(promptId, It.IsAny<AIPromptExecutionRequest>(), It.IsAny<AIPromptExecutionOptions>(), It.IsAny<CancellationToken>()))
                .Callback<Guid, AIPromptExecutionRequest, AIPromptExecutionOptions, CancellationToken>((_, _, o, _) => seen = o)
                .ReturnsAsync(new AIPromptExecutionResult { Content = "ok", ResultOptions = [] });

            var modelResolver = new Mock<IAIEditableModelResolver>();
            modelResolver
                .Setup(x => x.ResolveModel(typeof(PromptTestFeatureConfig), It.IsAny<object?>(), It.IsAny<AIEditableModelSchema?>()))
                .Returns(new PromptTestFeatureConfig { PropertyAlias = "title" });
            var infrastructure = new Mock<IAITestFeatureInfrastructure>();
            infrastructure.SetupGet(x => x.ContextResolver).Returns(new AITestContextResolver());
            infrastructure.SetupGet(x => x.SchemaBuilder).Returns(Mock.Of<IAIEditableModelSchemaBuilder>());
            infrastructure.SetupGet(x => x.ModelResolver).Returns(modelResolver.Object);

            var feature = new PromptTestFeature(promptService.Object, infrastructure.Object);
            var test = new AITest
            {
                Alias = "prompt-test",
                Name = "Prompt test",
                TestFeatureId = "prompt",
                TestTargetId = promptId,
                TestFeatureConfig = JsonSerializer.SerializeToElement(new { propertyAlias = "title" }),
            };

            await feature.ExecuteAsync(test, 1, null, null, null, CancellationToken.None);

            seen.ShouldNotBeNull();
            seen.Unattended.ShouldBeTrue();
        }

        // MEM-19 AC14: the unattended mark reaches the runtime context the chat service sees, next to the opt-in
        [Fact]
        public async Task TheRuntimeContext_CarriesTheUnattendedRunKey()
        {
            var prompt = NewPrompt();
            prompt.IncludePersonalContext = true;

            var seen = await RunAndReadFlagAsync(
                prompt,
                new AIPromptExecutionOptions { ValidateScope = false, Unattended = true },
                CoreConstants.ContextKeys.UnattendedRun);

            seen.ShouldBe(true);
        }

        [Fact]
        public async Task AnOrdinaryRun_DoesNotCarryTheUnattendedRunKey()
        {
            var prompt = NewPrompt();
            prompt.IncludePersonalContext = true;

            var seen = await RunAndReadFlagAsync(
                prompt,
                new AIPromptExecutionOptions { ValidateScope = false },
                CoreConstants.ContextKeys.UnattendedRun);

            seen.ShouldNotBe(true);
        }
    }

    #endregion
}
