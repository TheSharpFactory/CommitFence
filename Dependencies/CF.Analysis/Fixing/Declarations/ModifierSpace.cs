using System.Collections.Generic;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Every modifier text a declaration could have, with no code at hand: an access, static, readonly, an inheritance modifier,
/// partial and async, each there or not, in the order the writer of the model writes them: the access, static, new, readonly,
/// the other inheritance modifiers, then partial and async. It is what a rule is asked about before any declaration is looked at.
/// </summary>
internal static class ModifierSpace
{
    /// <summary>The texts, each once.</summary>
    public static IReadOnlyList<PropertyValue> All { get; } = Create();

    private static List<PropertyValue> Create()
    {
        var values = new List<PropertyValue>();
        var inheritance = new List<string> { string.Empty };

        inheritance.AddRange(ModifierKeywords.Inheritance);

        foreach(var access in AccessValues.AllModifiers)
        {
            foreach(var keyword in inheritance)
            {
                AddFlagged(values, access, keyword);
            }
        }

        return values;
    }

    // The sixteen ways static, readonly, partial and async can each be there or not, written in the order of the writer of the model:
    // new stands before readonly, every other inheritance modifier after it.
    private static void AddFlagged(List<PropertyValue> values, AccessModifiers access, string inheritance)
    {
        var hides = string.CompareOrdinal(inheritance, ModifierKeywords.New) == 0;

        for(var i = 0; i < 16; i++)
        {
            var words = new List<string>();

            if(access != AccessModifiers.None)
                words.Add(AccessValues.TextOf(access));

            if((i & 1) != 0)
                words.Add(ModifierKeywords.Static);

            if(hides)
                words.Add(inheritance);

            if((i & 2) != 0)
                words.Add(ModifierKeywords.Readonly);

            if(inheritance.Length > 0 && !hides)
                words.Add(inheritance);

            if((i & 4) != 0)
                words.Add(ModifierKeywords.Partial);

            if((i & 8) != 0)
                words.Add(ModifierKeywords.Async);

            values.Add(PropertyValue.FromText(ModifierTexts.Join(words)));
        }
    }
}