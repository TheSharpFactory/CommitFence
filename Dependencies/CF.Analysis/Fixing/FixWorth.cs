using CF.Analysis.Catalog.Types;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// Whether a rule is worth looking for a fix of, told from the rule and the writers alone: no code is read.
/// </summary>
internal static class FixWorth
{
    public static bool IsWorthLooking(RuleDefinition rule, WriterCatalog writers)
    {
        if(rule.Forbid)
            return CanStopLooking(rule, writers);

        return CanSatisfy(rule, writers);
    }

    // A rule that requires needs a writer for every required property, with a value the rule accepts.
    private static bool CanSatisfy(RuleDefinition rule, WriterCatalog writers)
    {
        if(rule.Require.Count == 0)
            return false;

        foreach(var condition in rule.Require)
        {
            if(!CanReachWantedValue(rule, condition.PropertyName, writers))
                return false;
        }

        return true;
    }

    // A rule that forbids needs one way: a property of the where that can be given a value the where refuses, or the
    // plain form of a kind of construct the where names.
    private static bool CanStopLooking(RuleDefinition rule, WriterCatalog writers)
    {
        var isConstruct = string.CompareOrdinal(rule.ArtifactType, ConstructType.Name) == 0;

        foreach(var condition in rule.Where)
        {
            if(isConstruct && string.CompareOrdinal(condition.PropertyName, ConstructType.Kind) == 0)
                continue;

            if(CanReachWantedValue(rule, condition.PropertyName, writers))
                return true;
        }

        return isConstruct && NamesKindWithPlainForm(rule, writers);
    }

    private static bool CanReachWantedValue(RuleDefinition rule, string property, WriterCatalog writers)
    {
        var writer = writers.FindWriter(rule.ArtifactType, property);

        if(writer == null)
            return false;

        var wants = new PropertyWants(rule, property);

        return wants.WantsAny(writer.ReachableAnywhere(wants.Named));
    }

    private static bool NamesKindWithPlainForm(RuleDefinition rule, WriterCatalog writers)
    {
        foreach(var condition in rule.Where)
        {
            if(string.CompareOrdinal(condition.PropertyName, ConstructType.Kind) != 0)
                continue;

            if(condition.Comparison != Comparison.Is && condition.Comparison != Comparison.IsOneOf)
                continue;

            foreach(var value in condition.ExpectedValues)
            {
                if(writers.FindPlainForm(value.Text) != null)
                    return true;
            }
        }

        return false;
    }
}