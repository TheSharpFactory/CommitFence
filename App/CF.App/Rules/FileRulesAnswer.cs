using System.Collections.Generic;
using CF.Core.Code;

namespace CF.App.Rules;

/// <summary>
/// What a reading of the rules of .editorconfig found: the listings, or the words that say why there are none.
/// </summary>
internal sealed class FileRulesAnswer
{
    public FileRulesAnswer(IReadOnlyList<FileRuleListing> listings, string problem)
    {
        Listings = listings;
        Problem = problem;
    }

    /// <summary>
    /// The rules and notes of each file read; nothing when the reading failed.
    /// </summary>
    public IReadOnlyList<FileRuleListing> Listings { get; }

    /// <summary>
    /// The words that say why the reading failed; nothing when it worked.
    /// </summary>
    public string Problem { get; }
}