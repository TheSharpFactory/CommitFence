using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.App.Rules;

/// <summary>
/// The values a rule's condition expects, as the texts the page shows and writes.
/// </summary>
internal static class ConditionValueTexts
{
    public static List<string> Of(RuleCondition condition)
    {
        var texts = new List<string>();

        foreach(var value in condition.ExpectedValues)
        {
            texts.Add(value.ToString());
        }

        return texts;
    }
}