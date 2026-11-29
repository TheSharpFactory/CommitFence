using CF.Core.Rules;

namespace CF.App.Tests.Support;

/// <summary>
/// The change of strictness that ignores what it is given and answers the one mapping it holds.
/// </summary>
internal sealed class FixedStrictness
{
    private readonly Strictness _strictness;

    public FixedStrictness(Strictness strictness)
    {
        _strictness = strictness;
    }

    /// <summary>
    /// The mapping the settings take on, whatever they held before.
    /// </summary>
    /// <param name="before">The mapping the settings held.</param>
    /// <returns>The one mapping this holds.</returns>
    public Strictness Change(Strictness before)
    {
        return _strictness;
    }
}