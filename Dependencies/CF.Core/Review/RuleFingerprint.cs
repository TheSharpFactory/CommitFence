using System.Collections.Generic;
using System.Globalization;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// A line of text that is the same for two rules exactly when they are defined the same way, so that findings of the
/// same rule ID from two different trees are told apart when the trees define the rule differently.
/// </summary>
internal static class RuleFingerprint
{
    private static char Separator { get; } = '\u001f';

    public static string Of(ReviewedRule rule)
    {
        if(rule == null)
            return string.Empty;

        return Of(rule.Team) + Separator + Of(rule.File);
    }

    private static string Of(RuleDefinition rule)
    {
        if(rule == null)
            return string.Empty;

        var parts = new List<string>
        {
            rule.Id, rule.Language, rule.ArtifactType, rule.Severity.ToString(), rule.Title, rule.Forbid.ToString(), rule.Enabled.ToString(),
            rule.Message == null ? string.Empty : rule.Message, rule.Why == null ? string.Empty : rule.Why, string.Join(",", rule.Paths),
            Of(rule.Where), Of(rule.Require)
        };

        return string.Join(Separator, parts);
    }

    private static string Of(IReadOnlyList<RuleCondition> conditions)
    {
        var descriptions = new List<string>();

        foreach(var condition in conditions)
        {
            var values = new List<string>();

            foreach(var value in condition.ExpectedValues)
            {
                values.Add(value.ToString());
            }

            descriptions.Add($"{condition.PropertyName} {condition.Comparison} {string.Join(",", values)}");
        }

        return string.Join(";", descriptions);
    }

    private static string Of(FileRule rule)
    {
        if(rule == null)
            return string.Empty;

        var places = new List<string>();

        foreach(var place in rule.Places)
        {
            places.Add($"{place.Pattern}={place.Setting}");
        }

        var text = rule.Id + Separator + rule.Title + Separator + string.Join(";", places);

        if(rule.Preference != null)
            text += Separator + "preference" + Separator + Of(rule.Preference);

        if(rule.SeveritySource != null)
            text += Separator + "severity" + Separator + Of(rule.SeveritySource);

        return text;
    }

    private static string Of(FileRuleOrigin origin)
    {
        return string.Join(Separator, origin.File, origin.Section, origin.Key, origin.Value, origin.Line.ToString(CultureInfo.InvariantCulture));
    }
}