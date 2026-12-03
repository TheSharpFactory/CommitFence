using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// The decision for a rule that forbids: it must leave one way only, a property of the where or the plain form of a construct.
/// </summary>
internal static class ForbiddingDecision
{
    public static FixDecision Decide(RuleDefinition rule, ArtifactNeed need, Place place, WriterCatalog writers)
    {
        var kind = KindOf(place);
        var plainForm = FindPlainForm(kind, writers);
        var ways = new List<PropertyWay>();
        var blocked = new List<PropertyWay>();
        var words = new List<string>();

        if(plainForm != null)
            words.Add(kind);

        foreach(var property in PropertiesInOrder(need.Conditions, place.Artifact, kind == null ? null : ConstructType.Kind))
        {
            var way = PropertyWay.Find(rule, property, place, writers);

            if(way.IsOpen)
            {
                ways.Add(way);
                words.Add(property);
            }
            else
            {
                blocked.Add(way);
            }
        }

        if(words.Count > 1)
            return FixDecision.NoFix(FixReasons.MoreThanOneWay(words));

        if(plainForm != null)
            return PlainFormStep(plainForm);

        if(ways.Count == 1)
            return ways[0].Decide();

        return NoWay(rule, kind, blocked);
    }

    private static FixDecision PlainFormStep(IPlainForm plainForm)
    {
        var steps = new List<FixStep>
        {
            FixStep.Removing(plainForm)
        };

        return FixDecision.Fix(steps);
    }

    private static FixDecision NoWay(RuleDefinition rule, string kind, IReadOnlyList<PropertyWay> blocked)
    {
        if(kind != null)
            return FixDecision.NoFix(FixReasons.NoPlainForm(kind));

        if(blocked.Count == 0)
            return FixDecision.NoFix(FixReasons.ForbidsEvery(rule.ArtifactType));

        return FixDecision.NoFix(ReasonOfBlocked(blocked));
    }

    // The reason of the first property that has a writer, which says what stopped it; else the first one.
    private static string ReasonOfBlocked(IReadOnlyList<PropertyWay> blocked)
    {
        foreach(var way in blocked)
        {
            if(way.HasWriter)
                return way.Reason;
        }

        return blocked[0].Reason;
    }

    // The kind of a construct is written only by its plain form; any other artifact has no kind that counts.
    private static string KindOf(Place place)
    {
        if(string.CompareOrdinal(place.Artifact.Type, ConstructType.Name) != 0)
            return null;

        var property = place.Artifact.FindProperty(ConstructType.Kind);

        if(property == null)
            return null;

        return property.Value.Text;
    }

    private static IPlainForm FindPlainForm(string kind, WriterCatalog writers)
    {
        if(kind == null)
            return null;

        return writers.FindPlainForm(kind);
    }

    // The properties of the conditions, in the order the artifact lists its own, which is the order of the catalog;
    // those the artifact does not list follow in the order of the rule.
    private static List<string> PropertiesInOrder(IReadOnlyList<RuleCondition> conditions, Artifact artifact, string skipped)
    {
        var ordered = new List<string>();

        foreach(var property in artifact.Properties)
        {
            if(HasConditionOn(conditions, property.Name) && string.CompareOrdinal(property.Name, skipped) != 0 && !ordered.Contains(property.Name))
                ordered.Add(property.Name);
        }

        foreach(var condition in conditions)
        {
            if(string.CompareOrdinal(condition.PropertyName, skipped) != 0 && !ordered.Contains(condition.PropertyName))
                ordered.Add(condition.PropertyName);
        }

        return ordered;
    }

    private static bool HasConditionOn(IReadOnlyList<RuleCondition> conditions, string property)
    {
        foreach(var condition in conditions)
        {
            if(string.CompareOrdinal(condition.PropertyName, property) == 0)
                return true;
        }

        return false;
    }
}