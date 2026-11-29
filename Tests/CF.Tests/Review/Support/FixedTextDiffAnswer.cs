using System.Collections.Generic;

namespace CF.Tests.Review.Support;

/// <summary>
/// Returns one fixed text-mode diff answer regardless of the requested file pairs.
/// </summary>
internal sealed class FixedTextDiffAnswer
{
    private readonly string _diff;

    public FixedTextDiffAnswer(string diff)
    {
        _diff = diff;
    }

    public string Answer(IReadOnlyList<IReadOnlyList<string>> names)
    {
        return _diff;
    }
}