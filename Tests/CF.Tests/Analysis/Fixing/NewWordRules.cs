using CF.Core.Rules;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The rules the tests of the else body, the line endings, the variables and the three plain forms use. Each is written for
/// the test, with a made-up id.
/// </summary>
internal static class NewWordRules
{
    /// <summary>A rule that requires the else of the if statements that have a block or a statement after it to be one of the two.</summary>
    public static RuleDefinition ElseBody(string id, string value)
    {
        var where = Conditions(Condition("elseBody", Comparison.IsOneOf, Text("block"), Text("statement")));
        var require = Conditions(Condition("elseBody", Comparison.Is, Text(value)));

        return Requiring(id, "if-statement", where, require);
    }

    /// <summary>A rule that requires the else of every if statement, with or without one, to be one value.</summary>
    public static RuleDefinition ElseBodyOfAnyIf(string id, string value)
    {
        var require = Conditions(Condition("elseBody", Comparison.Is, Text(value)));

        return Requiring(id, "if-statement", NoConditions, require);
    }

    /// <summary>A rule that requires the line endings of a file to be one value.</summary>
    public static RuleDefinition LineEndings(string id, string value)
    {
        var require = Conditions(Condition("lineEndings", Comparison.Is, Text(value)));

        return Requiring(id, "file", NoConditions, require);
    }

    /// <summary>A rule that requires the line endings of a file to be one of two values.</summary>
    public static RuleDefinition LineEndingsOneOf(string id, string first, string second)
    {
        var require = Conditions(Condition("lineEndings", Comparison.IsOneOf, Text(first), Text(second)));

        return Requiring(id, "file", NoConditions, require);
    }

    /// <summary>A rule that requires the number of variables of a field declaration to meet a comparison.</summary>
    public static RuleDefinition Variables(string id, Comparison comparison, long number)
    {
        var require = Conditions(Condition("variables", comparison, Number(number)));

        return Requiring(id, "field", NoConditions, require);
    }

    /// <summary>A rule that forbids one kind of construct.</summary>
    public static RuleDefinition ForbidKind(string id, string kind)
    {
        var where = Conditions(Condition("kind", Comparison.Is, Text(kind)));

        return Forbidding(id, "construct", where);
    }
}