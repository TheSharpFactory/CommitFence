using CF.Core.Code;
using CF.Core.Rules;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// Builds the rules about the written access that the tests of the declaration writers use. Every rule is made up for the test.
/// </summary>
internal static class DeclarationFixSupport
{
    /// <summary>A rule that requires every declaration of the type to write this access.</summary>
    public static RuleDefinition Access(string id, string artifactType, string access)
    {
        var require = Conditions(Condition("writtenAccess", Comparison.Is, Text(access)));

        return Requiring(id, artifactType, NoConditions, require);
    }

    /// <summary>A rule that requires every declaration of the type to write one of two accesses.</summary>
    public static RuleDefinition AccessOneOf(string id, string artifactType, string first, string second)
    {
        var require = Conditions(Condition("writtenAccess", Comparison.IsOneOf, Text(first), Text(second)));

        return Requiring(id, artifactType, NoConditions, require);
    }

    /// <summary>A rule that requires every declaration of the type to have this value of the property.</summary>
    public static RuleDefinition Value(string id, string artifactType, string property, PropertyValue value)
    {
        var require = Conditions(Condition(property, Comparison.Is, value));

        return Requiring(id, artifactType, NoConditions, require);
    }

    /// <summary>A rule that requires the modifiers of every declaration of the type to match the pattern.</summary>
    public static RuleDefinition ModifiersMatching(string id, string artifactType, string pattern)
    {
        var require = Conditions(Condition("modifiers", Comparison.Matches, Text(pattern)));

        return Requiring(id, artifactType, NoConditions, require);
    }

    /// <summary>A rule that requires the modifiers of every declaration of the type to be one of two texts.</summary>
    public static RuleDefinition ModifiersOneOf(string id, string artifactType, string first, string second)
    {
        var require = Conditions(Condition("modifiers", Comparison.IsOneOf, Text(first), Text(second)));

        return Requiring(id, artifactType, NoConditions, require);
    }

    /// <summary>A rule that forbids the declarations of the type whose modifiers match the pattern.</summary>
    public static RuleDefinition ForbiddingModifiersMatching(string id, string artifactType, string pattern)
    {
        var where = Conditions(Condition("modifiers", Comparison.Matches, Text(pattern)));

        return Forbidding(id, artifactType, where);
    }
}