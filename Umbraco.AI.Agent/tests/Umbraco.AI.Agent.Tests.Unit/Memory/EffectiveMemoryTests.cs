// MEM-02 (AC3, AC5), MEM-03 (AC3, AC5, AC6), MEM-12 (AC5, AC8, AC9) - the effective memory of a run
using Moq;
using Shouldly;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Settings;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Infrastructure.Persistence.Querying;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: AIEffectiveMemoryResolver, which the memory provider (T11) calls at the start of a run,
// over the real AIMemorySettings definitions and the real AIMemoryUserPreference on an in-memory
// IUserDataService. The provider's block and tools (what MEM-02 AC3 and MEM-12 AC5 end with) are T11's.
public class EffectiveMemoryTests
{
    private static readonly Guid _userKey = Guid.NewGuid();

    private sealed class FakeUserDataService : IUserDataService
    {
        public List<IUserData> Rows { get; } = [];

        public int Reads { get; private set; }

        public Task<IUserData?> GetAsync(Guid key) => Task.FromResult(Rows.FirstOrDefault(r => r.Key == key));

        public Task<PagedModel<IUserData>> GetAsync(int skip, int take, IUserDataFilter? filter = null)
        {
            Reads++;
            var query = Rows.AsEnumerable();
            if (filter?.UserKeys is { Count: > 0 } users) query = query.Where(r => users.Contains(r.UserKey));
            if (filter?.Groups is { Count: > 0 } groups) query = query.Where(r => groups.Contains(r.Group));
            if (filter?.Identifiers is { Count: > 0 } ids) query = query.Where(r => ids.Contains(r.Identifier));
            var items = query.ToList();
            return Task.FromResult(new PagedModel<IUserData> { Total = items.Count, Items = items.Skip(skip).Take(take) });
        }

        public Task<Attempt<IUserData, UserDataOperationStatus>> CreateAsync(IUserData userData)
        {
            Rows.Add(userData);
            return Task.FromResult(Attempt<IUserData, UserDataOperationStatus>.Succeed(UserDataOperationStatus.Success, userData));
        }

        public Task<Attempt<IUserData, UserDataOperationStatus>> UpdateAsync(IUserData userData)
            => Task.FromResult(Attempt<IUserData, UserDataOperationStatus>.Succeed(UserDataOperationStatus.Success, userData));

        public Task<Attempt<UserDataOperationStatus>> DeleteAsync(Guid key) => throw new NotSupportedException();
    }

    private sealed class Harness
    {
        private readonly Dictionary<string, object?> _saved = [];

        public Harness()
        {
            UserData = new FakeUserDataService();
            Preference = new AIMemoryUserPreference(UserData);

            var definitions = new AIMemorySettings().GetDefinitions().ToDictionary(d => d.Key);
            var settings = new Mock<IAISettingsService>();
            settings.Setup(s => s.GetSettingValueAsync<bool>(AIMemorySettings.EnabledKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => (bool)Value(definitions, AIMemorySettings.EnabledKey)!);
            settings.Setup(s => s.GetSettingValueAsync<AIPersonalMemoryPolicy>(AIMemorySettings.PersonalMemoryKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => (AIPersonalMemoryPolicy)Value(definitions, AIMemorySettings.PersonalMemoryKey)!);
            Resolver = new AIEffectiveMemoryResolver(settings.Object, Preference);
        }

        public FakeUserDataService UserData { get; }

        public AIMemoryUserPreference Preference { get; }

        public AIEffectiveMemoryResolver Resolver { get; }

        public Harness SiteMemory(bool enabled) { _saved[AIMemorySettings.EnabledKey] = enabled; return this; }

        public Harness Policy(AIPersonalMemoryPolicy policy) { _saved[AIMemorySettings.PersonalMemoryKey] = policy; return this; }

        public Task<AIEffectiveMemory> Run(AIAgentMemoryMode mode) => Resolver.ResolveAsync(mode, _userKey);

        private object? Value(Dictionary<string, AISettingDefinition> definitions, string key)
            => _saved.TryGetValue(key, out var v) ? v : definitions[key].DefaultValue;
    }

    #region Happy path

    // MEM-03 AC6 (R1b)
    public class GivenAWorkAndPersonAgentAndNothingChanged
    {
        private readonly Task<AIEffectiveMemory> _run = new Harness().Run(AIAgentMemoryMode.WorkAndPerson);

        [Fact]
        public async Task Run_UsesAboutYou() => (await _run).UsesAboutYou.ShouldBeTrue();

        [Fact]
        public async Task Run_UsesSpaces() => (await _run).UsesSpaces.ShouldBeTrue();

        [Fact]
        public async Task Run_ReportsTheInputsItUsed()
            => (await _run).Inputs.ShouldBe(new AIMemoryInputs(AIAgentMemoryMode.WorkAndPerson, true, AIPersonalMemoryPolicy.Allowed, true));
    }

    // MEM-12 AC9 (R1f): the user's own choice survives a policy change
    public class GivenAUserWhoTurnedTheSwitchOnUnderOptIn
    {
        private readonly Harness _harness;

        public GivenAUserWhoTurnedTheSwitchOnUnderOptIn()
        {
            _harness = new Harness().Policy(AIPersonalMemoryPolicy.OptIn);
            _harness.Preference.SetAboutYouEnabledAsync(_userKey, true).GetAwaiter().GetResult();
            _harness.Policy(AIPersonalMemoryPolicy.Allowed);
            _harness.Run(AIAgentMemoryMode.WorkAndPerson).GetAwaiter().GetResult();
            _harness.Policy(AIPersonalMemoryPolicy.OptIn);
        }

        [Fact]
        public async Task Run_SwitchIsOn() => (await _harness.Run(AIAgentMemoryMode.WorkAndPerson)).Inputs.PersonalSwitch.ShouldBeTrue();

        [Fact]
        public async Task Run_UsesAboutYou() => (await _harness.Run(AIAgentMemoryMode.WorkAndPerson)).UsesAboutYou.ShouldBeTrue();
    }

    // The switch is only stored once flipped, and flipping twice keeps one row
    public class GivenAUserWhoFlipsTheSwitchTwice
    {
        private readonly Harness _harness = new();

        [Fact]
        public async Task NothingIsStoredBeforeTheFirstFlip()
        {
            await _harness.Run(AIAgentMemoryMode.WorkAndPerson);
            _harness.UserData.Rows.ShouldBeEmpty();
        }

        [Fact]
        public async Task OneRowIsKept()
        {
            await _harness.Preference.SetAboutYouEnabledAsync(_userKey, false);
            await _harness.Preference.SetAboutYouEnabledAsync(_userKey, true);
            _harness.UserData.Rows.Count.ShouldBe(1);
        }

        [Fact]
        public async Task TheLastChoiceIsRead()
        {
            await _harness.Preference.SetAboutYouEnabledAsync(_userKey, false);
            await _harness.Preference.SetAboutYouEnabledAsync(_userKey, true);
            (await _harness.Preference.GetAboutYouEnabledAsync(_userKey)).ShouldBe(true);
        }
    }

    // A WorkAndPerson-only lookup: Work and Off agents never read the user's switch
    public class GivenAnAgentThatCannotUseAboutYou
    {
        [Theory]
        [InlineData(AIAgentMemoryMode.Off)]
        [InlineData(AIAgentMemoryMode.Work)]
        public async Task Run_DoesNotReadTheUsersSwitch(AIAgentMemoryMode mode)
        {
            var harness = new Harness();
            await harness.Run(mode);
            harness.UserData.Reads.ShouldBe(0);
        }
    }

    // R1f: the personal switch after the site policy, whatever any agent's mode or the site switch
    public class GivenThePersonalSwitchAfterThePolicy
    {
        [Fact]
        public async Task OptInUntouched_IsOff()
            => (await new Harness().Policy(AIPersonalMemoryPolicy.OptIn).Resolver.ResolvePersonalSwitchAsync(_userKey)).ShouldBeFalse();

        [Fact]
        public async Task AllowedUntouched_IsOn()
            => (await new Harness().Policy(AIPersonalMemoryPolicy.Allowed).Resolver.ResolvePersonalSwitchAsync(_userKey)).ShouldBeTrue();

        [Fact]
        public async Task NotAllowed_IsOff()
            => (await new Harness().Policy(AIPersonalMemoryPolicy.NotAllowed).Resolver.ResolvePersonalSwitchAsync(_userKey)).ShouldBeFalse();

        [Fact]
        public async Task NotAllowedWithAStoredOn_IsOff()
        {
            var harness = new Harness().Policy(AIPersonalMemoryPolicy.NotAllowed);
            await harness.Preference.SetAboutYouEnabledAsync(_userKey, true);

            (await harness.Resolver.ResolvePersonalSwitchAsync(_userKey)).ShouldBeFalse();
        }

        [Fact]
        public async Task StoredOnUnderOptIn_Wins()
        {
            var harness = new Harness().Policy(AIPersonalMemoryPolicy.OptIn);
            await harness.Preference.SetAboutYouEnabledAsync(_userKey, true);

            (await harness.Resolver.ResolvePersonalSwitchAsync(_userKey)).ShouldBeTrue();
        }

        [Fact]
        public async Task StoredOffUnderAllowed_Wins()
        {
            var harness = new Harness().Policy(AIPersonalMemoryPolicy.Allowed);
            await harness.Preference.SetAboutYouEnabledAsync(_userKey, false);

            (await harness.Resolver.ResolvePersonalSwitchAsync(_userKey)).ShouldBeFalse();
        }

        [Fact]
        public async Task SiteSwitchOff_StillGivesThePolicyBasedValue()
            => (await new Harness().SiteMemory(false).Policy(AIPersonalMemoryPolicy.Allowed).Resolver.ResolvePersonalSwitchAsync(_userKey)).ShouldBeTrue();
    }

    #endregion

    #region Sad path

    // MEM-02 AC3 (R1c)
    public class GivenTheSiteSwitchIsOffAndTheAgentIsWorkAndPerson
    {
        private readonly Task<AIEffectiveMemory> _run = new Harness().SiteMemory(false).Run(AIAgentMemoryMode.WorkAndPerson);

        [Fact]
        public async Task Run_BehavesAsOff() => (await _run).Mode.ShouldBe(AIAgentMemoryMode.Off);

        [Fact]
        public async Task Run_UsesNoSpaces() => (await _run).UsesSpaces.ShouldBeFalse();

        [Fact]
        public async Task Run_UsesNoAboutYou() => (await _run).UsesAboutYou.ShouldBeFalse();
    }

    // MEM-03 AC3 (R1)
    public class GivenAnAgentSetToOff
    {
        private readonly Task<AIEffectiveMemory> _run = new Harness().Run(AIAgentMemoryMode.Off);

        [Fact]
        public async Task Run_BehavesAsOff() => (await _run).Mode.ShouldBe(AIAgentMemoryMode.Off);
    }

    // MEM-03 AC5 (R1a)
    public class GivenAWorkAgent
    {
        private readonly Task<AIEffectiveMemory> _run = new Harness().Run(AIAgentMemoryMode.Work);

        [Fact]
        public async Task Run_UsesSpaces() => (await _run).UsesSpaces.ShouldBeTrue();

        [Fact]
        public async Task Run_UsesNoAboutYou() => (await _run).UsesAboutYou.ShouldBeFalse();
    }

    // MEM-02 AC5 (R1e)
    public class GivenPersonalMemoryIsNotAllowedAndTheAgentIsWorkAndPerson
    {
        private readonly Task<AIEffectiveMemory> _run
            = new Harness().Policy(AIPersonalMemoryPolicy.NotAllowed).Run(AIAgentMemoryMode.WorkAndPerson);

        [Fact]
        public async Task Run_BehavesAsWork() => (await _run).Mode.ShouldBe(AIAgentMemoryMode.Work);

        [Fact]
        public async Task Run_UsesNoAboutYou() => (await _run).UsesAboutYou.ShouldBeFalse();
    }

    // MEM-02 AC5: even a user who turned their switch on earlier is held back by NotAllowed
    public class GivenPersonalMemoryIsNotAllowedAndTheUserSwitchedOn
    {
        [Fact]
        public async Task Run_UsesNoAboutYou()
        {
            var harness = new Harness();
            await harness.Preference.SetAboutYouEnabledAsync(_userKey, true);
            harness.Policy(AIPersonalMemoryPolicy.NotAllowed);

            (await harness.Run(AIAgentMemoryMode.WorkAndPerson)).UsesAboutYou.ShouldBeFalse();
        }
    }

    // MEM-12 AC5 (R1d)
    public class GivenAUserWhoTurnedTheSwitchOff
    {
        private readonly Harness _harness = new();

        [Fact]
        public async Task Run_UsesNoAboutYou()
        {
            await _harness.Preference.SetAboutYouEnabledAsync(_userKey, false);
            (await _harness.Run(AIAgentMemoryMode.WorkAndPerson)).UsesAboutYou.ShouldBeFalse();
        }

        [Fact]
        public async Task Run_StillUsesSpaces()
        {
            await _harness.Preference.SetAboutYouEnabledAsync(_userKey, false);
            (await _harness.Run(AIAgentMemoryMode.WorkAndPerson)).UsesSpaces.ShouldBeTrue();
        }
    }

    // MEM-12 AC8 (R1f)
    public class GivenOptInAndAUserWhoNeverTouchedTheSwitch
    {
        private readonly Task<AIEffectiveMemory> _run
            = new Harness().Policy(AIPersonalMemoryPolicy.OptIn).Run(AIAgentMemoryMode.WorkAndPerson);

        [Fact]
        public async Task Run_SwitchIsOff() => (await _run).Inputs.PersonalSwitch.ShouldBeFalse();

        [Fact]
        public async Task Run_UsesNoAboutYou() => (await _run).UsesAboutYou.ShouldBeFalse();
    }

    // The switch is stored per user
    public class GivenTwoUsers
    {
        [Fact]
        public async Task OneUsersChoice_DoesNotChangeTheOthers()
        {
            var harness = new Harness();
            await harness.Preference.SetAboutYouEnabledAsync(_userKey, false);

            (await harness.Preference.GetAboutYouEnabledAsync(Guid.NewGuid())).ShouldBeNull();
        }
    }

    #endregion
}
