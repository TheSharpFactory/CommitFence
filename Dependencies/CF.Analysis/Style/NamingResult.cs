using System.Collections.Generic;

namespace CF.Analysis.Style;

/// <summary>
/// What the naming rules found in one source file: names and places only, with no syntax and no model.
/// </summary>
internal sealed class NamingResult
{
    private readonly List<NamingMatch> _matches = new List<NamingMatch>();

    /// <summary>The names that break their rule, in the order of the file.</summary>
    public IReadOnlyList<NamingMatch> Matches
    {
        get
        {
            return _matches;
        }
    }

    /// <summary>
    /// Whether a name that breaks its rule was left out only because the file does not tell if the name is its type's own
    /// to choose.
    /// </summary>
    public bool MissingBinding { get; private set; }

    /// <summary>
    /// Adds a name that breaks its rule.
    /// </summary>
    /// <param name="match">The name.</param>
    public void Add(NamingMatch match)
    {
        _matches.Add(match);
    }

    /// <summary>
    /// Records that <see cref="MissingBinding" /> holds for the file.
    /// </summary>
    public void RecordMissingBinding()
    {
        MissingBinding = true;
    }
}