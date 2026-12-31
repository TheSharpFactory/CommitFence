using System;
using System.Collections.Generic;

namespace CF.Analysis.Style;

/// <summary>
/// What the checks of "var" and of written types found in one source file: places only, with no syntax and no model.
/// </summary>
internal sealed class VariableResult
{
    // two preferences can share an ID and a choice, and each has lines and a severity of its own; null while there is none
    private Dictionary<StyleOption, List<StyleMatch>> _matches;

    /// <summary>
    /// Whether a variable was left alone only because the file's model could not tell its kind or its type.
    /// </summary>
    public bool MissingBinding { get; private set; }

    /// <summary>
    /// Adds a variable that is not declared the way its check asks.
    /// </summary>
    /// <param name="option">The check of the variable's kind, which also tells the form asked for.</param>
    /// <param name="match">The place.</param>
    public void Add(StyleOption option, StyleMatch match)
    {
        if(_matches == null)
            _matches = new Dictionary<StyleOption, List<StyleMatch>>(ReferenceEqualityComparer.Instance);

        if(!_matches.TryGetValue(option, out var matches))
        {
            matches = new List<StyleMatch>();
            _matches.Add(option, matches);
        }

        matches.Add(match);
    }

    /// <summary>
    /// The places a check found, in the order they were added.
    /// </summary>
    /// <param name="option">The check, or null for one that is off.</param>
    /// <returns>The places; empty for a check that found none.</returns>
    public IReadOnlyList<StyleMatch> MatchesOf(StyleOption option)
    {
        if(option == null || _matches == null || !_matches.TryGetValue(option, out var matches))
            return Array.Empty<StyleMatch>();

        return matches;
    }

    /// <summary>
    /// Records that <see cref="MissingBinding" /> holds for the file.
    /// </summary>
    public void RecordMissingBinding()
    {
        MissingBinding = true;
    }
}