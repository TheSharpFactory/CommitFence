using System;
using System.Buffers;
using System.Globalization;

namespace CF.Core.Setup;

/// <summary>
/// A version of the product as it is compared: four whole numbers, never text. A version written
/// with fewer parts has zeros for the rest, so 0.1 is 0.1.0.0.
/// </summary>
public sealed class ProductVersion
{
    private static readonly SearchValues<char> _labelStarts = SearchValues.Create("+-");

    private static int PartCount { get; } = 4;
    private static int LongestPart { get; } = 6;

    private readonly int[] _parts;

    private ProductVersion(int[] parts)
    {
        _parts = parts;
    }

    /// <summary>
    /// Reads one to four numbers separated by dots, such as 0.1 or 1.0.0.12, and nothing else: no label, no spaces.
    /// </summary>
    /// <remarks>
    /// This is how a repository's value is read. Returns nothing when the text is not a version.
    /// </remarks>
    /// <param name="text">The version as it is written in the repository's settings.</param>
    /// <returns>The version, or nothing when the text is not a version.</returns>
    public static ProductVersion TryParse(string text)
    {
        return ReadNumbers(text.AsSpan());
    }

    /// <summary>
    /// Reads the program's own version as the build wrote it: the same numbers, and anything after a plus or a hyphen
    /// (a label such as -rc1 or a build number) is not part of the version and is dropped.
    /// </summary>
    /// <remarks>
    /// Returns nothing when the text is not a version.
    /// </remarks>
    /// <param name="text">The version as the build wrote it.</param>
    /// <returns>The version, or nothing when the text is not a version.</returns>
    public static ProductVersion TryParseOwn(string text)
    {
        return ReadNumbers(DropLabel(text.AsSpan().Trim()));
    }

    private static ProductVersion ReadNumbers(ReadOnlySpan<char> text)
    {
        var parts = new int[PartCount];
        var remaining = text;
        var count = 0;
        var more = true;

        while(more)
        {
            if(count == PartCount)
                return null;

            var dot = remaining.IndexOf('.');
            var number = dot < 0 ? remaining : remaining.Slice(0, dot);

            more = dot >= 0;
            remaining = more ? remaining.Slice(dot + 1) : ReadOnlySpan<char>.Empty;

            if(!IsWholeNumber(number))
                return null;

            parts[count] = int.Parse(number, CultureInfo.InvariantCulture);
            count++;
        }

        return new ProductVersion(parts);
    }

    /// <summary>
    /// Compares part by part, from the first.
    /// </summary>
    /// <param name="other">The version to compare with.</param>
    /// <returns>Less than zero when this version is older, zero when they are the same, more than zero when it is newer.</returns>
    public int CompareTo(ProductVersion other)
    {
        for(var i = 0; i < PartCount; i++)
        {
            var difference = _parts[i].CompareTo(other._parts[i]);

            if(difference != 0)
                return difference;
        }

        return 0;
    }

    /// <summary>
    /// The four numbers separated by dots.
    /// </summary>
    /// <returns>The version as text.</returns>
    public override string ToString()
    {
        return string.Join(".", _parts);
    }

    private static ReadOnlySpan<char> DropLabel(ReadOnlySpan<char> text)
    {
        var end = text.IndexOfAny(_labelStarts);

        return end < 0 ? text : text.Slice(0, end);
    }

    private static bool IsWholeNumber(ReadOnlySpan<char> text)
    {
        if(text.Length == 0 || text.Length > LongestPart)
            return false;

        foreach(var character in text)
        {
            if(!char.IsAsciiDigit(character))
                return false;
        }

        return true;
    }
}