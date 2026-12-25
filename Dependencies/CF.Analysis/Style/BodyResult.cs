using System;
using System.Collections.Generic;

namespace CF.Analysis.Style;

/// <summary>
/// What the checks of bodies found in one source file: places only, with no syntax and no model.
/// </summary>
internal sealed class BodyResult
{
    private readonly Dictionary<StyleOption, List<StyleMatch>> _matches = new Dictionary<StyleOption, List<StyleMatch>>();

    /// <summary>The checks that found something.</summary>
    public IReadOnlyCollection<StyleOption> MatchedOptions
    {
        get
        {
            return _matches.Keys;
        }
    }

    /// <summary>
    /// Whether a body was left alone only because the file's model could not prove that the change keeps its meaning.
    /// </summary>
    public bool MissingBinding { get; private set; }

    /// <summary>
    /// Adds a body that is not written the way its check asks.
    /// </summary>
    /// <param name="option">The check, which also tells the form asked for.</param>
    /// <param name="match">The place.</param>
    public void Add(StyleOption option, StyleMatch match)
    {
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
    /// <param name="option">The check.</param>
    /// <returns>The places; empty for a check that found none.</returns>
    public IReadOnlyList<StyleMatch> MatchesOf(StyleOption option)
    {
        return _matches.TryGetValue(option, out var matches) ? matches : Array.Empty<StyleMatch>();
    }

    /// <summary>
    /// Records that <see cref="MissingBinding" /> holds for the file.
    /// </summary>
    public void RecordMissingBinding()
    {
        MissingBinding = true;
    }
}