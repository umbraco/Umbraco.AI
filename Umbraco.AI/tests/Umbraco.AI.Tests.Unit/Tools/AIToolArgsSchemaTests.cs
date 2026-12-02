using System.Reflection;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Tools;

namespace Umbraco.AI.Tests.Unit.Tools;

public class AIToolArgsSchemaTests
{
    /// <summary>
    /// Every typed tool's arguments record, found as the type argument of <c>AIToolBase&lt;TArgs&gt;</c>.
    /// </summary>
    public static IEnumerable<object[]> ToolArgsTypes() =>
        typeof(AIToolBase<>).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsClass: true })
            .Select(t => (Tool: t, Args: GetArgsType(t)))
            .Where(x => x.Args is not null)
            .OrderBy(x => x.Tool.FullName)
            .Select(x => new object[] { x.Tool.Name, x.Args! });

    private static Type? GetArgsType(Type type)
    {
        for (var t = type.BaseType; t is not null; t = t.BaseType)
        {
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(AIToolBase<>))
            {
                return t.GetGenericArguments()[0];
            }
        }

        return null;
    }

    [Theory]
    [MemberData(nameof(ToolArgsTypes))]
    public void ArgsType_BuildsAFunctionSchema(string toolName, Type argsType)
    {
        // Building the function generates the JSON schema from the args record, as the factory does for
        // every agent's tools. A parameter default the schema generator can't serialize (such as
        // `Guid x = default`) throws here, which hangs every agent that has tools.
        var functionType = typeof(AIToolFunction<>).MakeGenericType(argsType);

        var function = Should.NotThrow(
            () => Activator.CreateInstance(functionType, Mock.Of<IAITool>(), toolName, "description", null),
            $"the schema for {toolName}'s arguments");

        function.ShouldNotBeNull();
    }

    [Fact]
    public void ToolArgsTypes_FindsTheTools()
    {
        ToolArgsTypes().Count().ShouldBeGreaterThan(20);
    }
}
