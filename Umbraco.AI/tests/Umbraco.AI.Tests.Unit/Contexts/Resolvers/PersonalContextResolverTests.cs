// MEM-19 — Agents and prompts use my personal context (AC1-AC5, AC10-AC14)
using Microsoft.Extensions.Options;

using Umbraco.AI.Core;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Tests.Common.Builders;

namespace Umbraco.AI.Tests.Unit.Contexts.Resolvers;

// Real entry point: IAIContextResolutionService with the real resolver chain (Profile, Content,
// KnowledgeSet, PersonalContextResolver, AdditionalResources), the runtime context accessor holding
// ContextKeys.IncludePersonalContext = true unless the scenario says otherwise, and a fake backoffice
// user. "The system prompt" is the formatted Always block; "the lookup tool" is the OnDemand tool list.
// AC6-AC9 are in the Agent and Prompt test projects (they set the flag).
public class PersonalContextResolverTests
{
    private static AIContextResource Text(string name, string content, AIContextResourceInjectionMode mode)
        => new AIContextResourceBuilder().WithName(name).AsText(content).WithInjectionMode(mode).Build();

    // Wires the real resolution service, processor and resolver chain around fake services.
    private sealed class Harness
    {
        private readonly Mock<IAIContextService> _contextService = new();
        private readonly Mock<IAIProfileService> _profileService = new();
        private readonly Mock<IAIPersonalContextService> _personalContextService = new();
        private readonly AIRuntimeContext _runtimeContext = new([]);
        private readonly Mock<IAIRuntimeContextAccessor> _accessor = new();
        private readonly Mock<IAISettingsService> _settingsService = new();
        private readonly AISettings _settings = new() { PersonalContextEnabled = true };

        public Harness(bool includePersonalContext = true)
        {
            if (includePersonalContext)
            {
                _runtimeContext.SetValue(Constants.ContextKeys.IncludePersonalContext, true);
            }

            _accessor.Setup(x => x.Context).Returns(_runtimeContext);
            _settingsService.Setup(x => x.GetSettingsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(_settings);
        }

        // Flips the site switch; the settings fake is read on every resolve, so this works mid-test.
        public Harness WithPersonalContextEnabled(bool enabled)
        {
            _settings.PersonalContextEnabled = enabled;
            return this;
        }

        public Harness WithUnattendedRun()
        {
            _runtimeContext.SetValue(Constants.ContextKeys.UnattendedRun, true);
            return this;
        }

        public Harness WithContext(AIContext context)
        {
            _contextService.Setup(x => x.GetContextAsync(context.Id, It.IsAny<CancellationToken>())).ReturnsAsync(context);
            return this;
        }

        public Harness WithProfileContext(Guid contextId)
        {
            var profile = new AIProfileBuilder()
                .WithSettings(new AIChatProfileSettings { ContextIds = [contextId] })
                .Build();
            _runtimeContext.SetValue(Constants.ContextKeys.ProfileId, profile.Id);
            _profileService.Setup(x => x.GetProfileAsync(profile.Id, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
            return this;
        }

        public Harness WithPersonalContext(IEnumerable<Guid>? contextIds = null, params AIContextResource[] resources)
        {
            _personalContextService.Setup(x => x.GetPersonalContextAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIPersonalContext
                {
                    UserKey = Guid.NewGuid(),
                    ContextIds = (contextIds ?? []).ToList(),
                    Resources = resources.ToList()
                });
            return this;
        }

        // No WithPersonalContext call means the service returns null: no signed-in user.
        public PersonalContextResolver Resolver()
            => new(_accessor.Object, _contextService.Object, _personalContextService.Object, _settingsService.Object);

        public async Task<AIResolvedContext> ResolveAsync()
        {
            IAIContextResolver[] chain =
            [
                new ProfileContextResolver(_accessor.Object, _contextService.Object, _profileService.Object),
                Resolver()
            ];
            return await new AIContextResolutionService(new AIContextResolverCollection(() => chain)).ResolveContextAsync();
        }

        public async Task<string> FormatAsync()
            => await new AIContextProcessor(new AIContextResourceTypeCollection(() => []), Options.Create(new AIContextOptions()))
                .ProcessContextForLlmAsync(await ResolveAsync());
    }

    #region Happy path

    public class GivenAnAlwaysResourceAndTheFlagSet
    {
        private readonly Harness _harness = new Harness().WithPersonalContext(null,
            Text("How I write product pages", "Short and punchy.", AIContextResourceInjectionMode.Always));

        // AC1
        [Fact]
        public async Task SystemPrompt_ContainsTheResource()
        {
            var systemPrompt = await _harness.FormatAsync();

            systemPrompt.ShouldContain("How I write product pages");
        }
    }

    public class GivenAnOnDemandResourceAndTheFlagSet
    {
        private readonly Harness _harness = new Harness().WithPersonalContext(null,
            Text("Spring catalogue 2027", "Lots of new lines.", AIContextResourceInjectionMode.OnDemand));

        // AC2
        [Fact]
        public async Task LookupTool_ListsTheResource()
        {
            var resolved = await _harness.ResolveAsync();

            resolved.OnDemandResources.ShouldContain(r => r.Name == "Spring catalogue 2027");
        }

        // AC3
        [Fact]
        public async Task SystemPrompt_DoesNotContainTheResource()
        {
            var resolved = await _harness.ResolveAsync();

            // The Always block (injected resources) must not carry it; it is only listed for lookup.
            resolved.InjectedResources.ShouldNotContain(r => r.Name == "Spring catalogue 2027");
        }

        [Fact]
        public async Task FormattedPrompt_DoesNotContainTheResourcesContent()
        {
            var systemPrompt = await _harness.FormatAsync();

            // The name is listed for lookup; the content stays out until it is asked for.
            systemPrompt.ShouldNotContain("Lots of new lines.");
        }
    }

    public class GivenAPickedContextAndTheFlagSet
    {
        private readonly Harness _harness;

        public GivenAPickedContextAndTheFlagSet()
        {
            var context = new AIContextBuilder().WithName("Nordhem brand voice")
                .AddResource(new AIContextResourceBuilder().WithName("Tone rules").AsText("Be warm.").AsAlwaysInjected())
                .Build();
            _harness = new Harness().WithContext(context).WithPersonalContext([context.Id]);
        }

        // AC4
        [Fact]
        public async Task SystemPrompt_ContainsTheContextsResource()
        {
            var systemPrompt = await _harness.FormatAsync();

            systemPrompt.ShouldContain("Tone rules");
        }
    }

    public class GivenTheSameContextFromTheProfileAndTheUser
    {
        private readonly Harness _harness;

        public GivenTheSameContextFromTheProfileAndTheUser()
        {
            var context = new AIContextBuilder().WithName("Nordhem brand voice")
                .AddResource(new AIContextResourceBuilder().WithName("Tone rules").AsText("Be warm.").AsAlwaysInjected())
                .Build();
            _harness = new Harness().WithContext(context).WithProfileContext(context.Id).WithPersonalContext([context.Id]);
        }

        // AC5
        [Fact]
        public async Task ContextsResources_AppearOnce()
        {
            var resolved = await _harness.ResolveAsync();

            resolved.AllResources.Count(r => r.Name == "Tone rules").ShouldBe(1);
        }
    }

    #endregion

    #region Sad path

    public class GivenNoBackofficeUser
    {
        // Flag set; the personal context service returns null (an Automate run).
        private readonly Harness _harness = new();

        // AC10
        [Fact]
        public async Task Resolver_ReturnsNothing()
        {
            var result = await _harness.Resolver().ResolveAsync();

            result.Resources.ShouldBeEmpty();
        }
    }

    public class GivenASignedInUserButNoFlag
    {
        private readonly Harness _harness = new Harness(includePersonalContext: false).WithPersonalContext(null,
            Text("How I write product pages", "Short and punchy.", AIContextResourceInjectionMode.Always));

        // AC11
        [Fact]
        public async Task Resolver_ReturnsNothing()
        {
            var result = await _harness.Resolver().ResolveAsync();

            result.Resources.ShouldBeEmpty();
        }
    }

    public class GivenAnUnattendedRunWithTheFlagSet
    {
        // Flag set and UnattendedRun set (an Automate action or a test run).
        private readonly Harness _harness = new Harness().WithUnattendedRun().WithPersonalContext(null,
            Text("How I write product pages", "Short and punchy.", AIContextResourceInjectionMode.Always));

        // AC14
        [Fact]
        public async Task SystemPrompt_DoesNotContainTheResource()
        {
            var systemPrompt = await _harness.FormatAsync();

            systemPrompt.ShouldNotContain("How I write product pages");
        }
    }

    public class GivenTheSitePersonalContextSwitchOff
    {
        // Flag set; the user has an Always resource; the site switch is off.
        private readonly Harness _harness = new Harness().WithPersonalContext(null,
            Text("How I write product pages", "Short and punchy.", AIContextResourceInjectionMode.Always))
            .WithPersonalContextEnabled(false);

        // AC12
        [Fact]
        public async Task Resolver_ReturnsNothing()
        {
            var result = await _harness.Resolver().ResolveAsync();

            result.Resources.ShouldBeEmpty();
        }
    }

    public class GivenTheSiteSwitchTurnedOffThenOnAgain
    {
        private readonly Harness _harness = new Harness().WithPersonalContext(null,
            Text("How I write product pages", "Short and punchy.", AIContextResourceInjectionMode.Always))
            .WithPersonalContextEnabled(false);

        // AC13
        [Fact]
        public async Task SystemPrompt_ContainsTheResourceAgain()
        {
            (await _harness.FormatAsync()).ShouldNotContain("How I write product pages");

            _harness.WithPersonalContextEnabled(true);
            var systemPrompt = await _harness.FormatAsync();

            systemPrompt.ShouldContain("How I write product pages");
        }
    }

    #endregion
}
