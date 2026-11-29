using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Core.Rules;

/// <summary>Finds languages by rule identifier and lists the available identifiers in registration order.</summary>
internal static class RuleLanguages
{
    public static ILanguage Find(IReadOnlyList<ILanguage> languages, string id)
    {
        foreach(var language in languages)
        {
            if(string.CompareOrdinal(language.Id, id) == 0)
                return language;
        }

        return null;
    }

    public static string Describe(IReadOnlyList<ILanguage> languages)
    {
        var names = new List<string>();

        foreach(var language in languages)
        {
            names.Add(language.Id);
        }

        return string.Join(", ", names);
    }
}