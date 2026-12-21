using System.Text.Json;
using System.Text.Json.Serialization;

using Umbraco.AI.Core.Versioning;

namespace Umbraco.AI.Tests.Unit.Versioning;

public class AIJsonComparerTests
{
    private sealed class Inner
    {
        public string? ApiKey { get; set; }

        [JsonPropertyName("custom_name")]
        public string? RenamedValue { get; set; }
    }

    private sealed class Outer
    {
        public Inner Settings { get; set; } = new();

        public object? Loose { get; set; }
    }

    private sealed class Permission
    {
        public bool CanRead { get; set; }
    }

    private sealed class PermissionHolder
    {
        public Dictionary<Guid, Permission> Permissions { get; set; } = new();

        public Dictionary<string, Permission> ByAlias { get; set; } = new();
    }

    private static List<AIValueChange> Compare(object from, object to, Func<string, bool>? isSensitive = null)
    {
        var changes = new List<AIValueChange>();
        AIJsonComparer.CompareObjects(from, to, "Config", changes, isSensitive).ShouldBeTrue();
        return changes;
    }

    [Fact]
    public void CompareObjects_NestedTypedObject_UsesPascalCaseMemberPath()
    {
        var changes = Compare(
            new Outer { Settings = new Inner { ApiKey = "a" } },
            new Outer { Settings = new Inner { ApiKey = "b" } });

        changes.Select(c => c.Path).ShouldBe(["Config.Settings.ApiKey"]);
    }

    [Fact]
    public void CompareObjects_JsonPropertyNameOverride_UsesCSharpMemberName()
    {
        var changes = Compare(
            new Outer { Settings = new Inner { RenamedValue = "a" } },
            new Outer { Settings = new Inner { RenamedValue = "b" } });

        changes.Select(c => c.Path).ShouldBe(["Config.Settings.RenamedValue"]);
    }

    [Fact]
    public void CompareObjects_GuidKeyedDictionary_KeepsKeyAndPascalCasesValueProperties()
    {
        var id = Guid.NewGuid();
        var changes = Compare(
            new PermissionHolder { Permissions = { [id] = new Permission { CanRead = false } } },
            new PermissionHolder { Permissions = { [id] = new Permission { CanRead = true } } });

        changes.Select(c => c.Path).ShouldBe([$"Config.Permissions.{id}.CanRead"]);
    }

    [Fact]
    public void CompareObjects_StringKeyedDictionary_DoesNotRecaseSerializedKey()
    {
        // DictionaryKeyPolicy is camelCase, so "Alias" serializes as "alias"; the comparer must not undo that.
        var changes = Compare(
            new PermissionHolder { ByAlias = { ["Alias"] = new Permission { CanRead = false } } },
            new PermissionHolder { ByAlias = { ["Alias"] = new Permission { CanRead = true } } });

        changes.Select(c => c.Path).ShouldBe(["Config.ByAlias.alias.CanRead"]);
    }

    [Fact]
    public void CompareObjects_UntypedJsonElementSettings_PascalCasesSegments()
    {
        using var fromDoc = JsonDocument.Parse("""{"apiKey":"a","nested":{"someValue":1}}""");
        using var toDoc = JsonDocument.Parse("""{"apiKey":"b","nested":{"someValue":2}}""");
        var from = new Outer { Loose = fromDoc.RootElement.Clone() };
        var to = new Outer { Loose = toDoc.RootElement.Clone() };

        var changes = Compare(from, to);

        changes.Select(c => c.Path).ShouldBe(["Config.Loose.ApiKey", "Config.Loose.Nested.SomeValue"], ignoreOrder: true);
    }

    [Fact]
    public void CompareObjects_SensitivePath_IsMasked()
    {
        var changes = Compare(
            new Outer { Settings = new Inner { ApiKey = "secret-a" } },
            new Outer { Settings = new Inner { ApiKey = "secret-b" } },
            path => path.EndsWith(".ApiKey", StringComparison.OrdinalIgnoreCase));

        var change = changes.ShouldHaveSingleItem();
        change.OldValue.ShouldBe("********");
        change.NewValue.ShouldBe("********");
    }
}
