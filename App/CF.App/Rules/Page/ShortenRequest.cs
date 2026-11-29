using System;
using System.Collections.Generic;

namespace CF.App.Rules.Page;

/// <summary>
/// What shortening the values of a condition to the room they have needs: the values, whether they are a list, the room, how a
/// text is measured, and how wide the words for the values left out are.
/// </summary>
internal sealed class ShortenRequest
{
    public IReadOnlyList<string> Values { get; init; }

    public bool IsList { get; init; }

    public double Room { get; init; }

    public Func<string, double> Measure { get; init; }

    public Func<int, double> MoreWidth { get; init; }
}