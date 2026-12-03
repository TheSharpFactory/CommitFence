using CF.Analysis.Catalog.Types;
using CF.Core.Code;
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
    // plain form of a kind of construct the where allows.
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

    // The decision takes the plain form of the kind of each construct, whatever the where says of the kind: the rule can be fixed
    // when some kind that has a plain form meets every condition the where has on the kind.
    private static bool NamesKindWithPlainForm(RuleDefinition rule, WriterCatalog writers)
    {
        foreach(var kind in writers.PlainFormKinds())
        {
            if(MeetsEveryConditionOnKind(rule, kind))
                return true;
        }

        return false;
    }

    private static bool MeetsEveryConditionOnKind(RuleDefinition rule, string kind)
    {
        var value = PropertyValue.FromText(kind);

        foreach(var condition in rule.Where)
        {
            if(string.CompareOrdinal(condition.PropertyName, ConstructType.Kind) == 0 && !condition.IsMetBy(value))
                return false;
        }

        return true;
    }
}