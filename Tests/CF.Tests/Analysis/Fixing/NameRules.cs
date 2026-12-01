using CF.Core.Rules;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The rules the tests of the fixes of names use. Each is written for the test, with a made-up id.
/// </summary>
internal static class NameRules
{
    /// <summary>A rule that forbids a member to be reached through this.</summary>
    public static RuleDefinition ForbidThisAccess(string id)
    {
        var where = Conditions(Condition("kind", Comparison.Is, Text("this-access")));

        return Forbidding(id, "construct", where);
    }

    /// <summary>A rule that forbids the .NET name of three types, written for the type that has the name.</summary>
    public static RuleDefinition ForbidNetNames(string id)
    {
        var where = Conditions(
            Condition("target", Comparison.IsOneOf, Text("System.Int32"), Text("System.String"), Text("System.Object")),
            Condition("writtenName", Comparison.IsOneOf, Text("Int32"), Text("String"), Text("Object")));

        return Forbidding(id, "usage", where);
    }

    /// <summary>A rule that asks every place of System.Int32 to be written with its .NET name.</summary>
    public static RuleDefinition AskNetNameOfInt32(string id)
    {
        var where = Conditions(Condition("target", Comparison.Is, Text("System.Int32")));
        var require = Conditions(Condition("writtenName", Comparison.Is, Text("Int32")));

        return Requiring(id, "usage", where, require);
    }

    /// <summary>A rule that forbids the keyword of the types with a keyword, written for the types that have one.</summary>
    public static RuleDefinition ForbidKeywords(string id)
    {
        var where = Conditions(
            Condition("target", Comparison.IsOneOf, Text("System.Int32"), Text("System.String")),
            Condition("writtenName", Comparison.IsOneOf, Text("int"), Text("string")));

        return Forbidding(id, "usage", where);
    }

    /// <summary>A rule that asks the counter of every for loop to be one name.</summary>
    public static RuleDefinition LoopCounterIs(string id, string name)
    {
        var where = Conditions(Condition("kind", Comparison.Is, Text("for")));
        var require = Conditions(Condition("counter", Comparison.Is, Text(name)));

        return Requiring(id, "loop", where, require);
    }

    /// <summary>A rule that asks the counter of every for loop to be one of two names.</summary>
    public static RuleDefinition LoopCounterIsOneOf(string id, string first, string second)
    {
        var where = Conditions(Condition("kind", Comparison.Is, Text("for")));
        var require = Conditions(Condition("counter", Comparison.IsOneOf, Text(first), Text(second)));

        return Requiring(id, "loop", where, require);
    }
}