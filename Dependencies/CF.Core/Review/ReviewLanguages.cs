using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Core.Review;

/// <summary>Resolves ownership of files in language registration order.</summary>
internal static class ReviewLanguages
{
    public static ILanguage OwnerOf(IReadOnlyList<ILanguage> languages, string path)
    {
        foreach(var language in languages)
        {
            if(language.OwnsFile(path))
                return language;
        }

        return null;
    }
}