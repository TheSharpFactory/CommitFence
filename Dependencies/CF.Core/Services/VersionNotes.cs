using System;
using System.Globalization;

namespace CF.Core.Services;

/// <summary>The release notes of one version: the text of its section of CHANGELOG.md and the date its heading gives.</summary>
public sealed record VersionNotes
{
    /// <summary>Creates a version notes.</summary>
    /// <param name="markdown">The notes for the version in Markdown.</param>
    /// <param name="released">The date in the heading, or null when omitted.</param>
    public VersionNotes(string markdown, DateOnly? released)
    {
        Markdown = markdown;
        Released = released;
    }

    /// <summary>The notes for the version in Markdown.</summary>
    public string Markdown { get; init; }

    /// <summary>The date in the heading, or null when omitted.</summary>
    public DateOnly? Released { get; init; }

    /// <summary>
    /// The section of a changelog for the version: the lines after its "## version" heading up to the next "##" heading, with the date
    /// the heading gives after its dash. Null when the changelog has no section for the version.
    /// </summary>
    /// <param name="changelog">The complete changelog text.</param>
    /// <param name="version">The version as written in the heading.</param>
    /// <returns>The release notes and heading date, or null when the section has no notes.</returns>
    public static VersionNotes Find(string changelog, string version)
    {
        var remaining = changelog.Replace("\r\n", "\n", StringComparison.Ordinal).AsSpan();
        var heading = FindHeading(ref remaining, version);

        if(heading.IsEmpty)
            return null;

        var body = SectionBody(remaining);

        return body.IsEmpty ? null : new VersionNotes(body.ToString(), DateOf(heading));
    }

    private static string HeadingPrefix { get; } = "## ";

    private static ReadOnlySpan<char> FindHeading(ref ReadOnlySpan<char> remaining, string version)
    {
        while(!remaining.IsEmpty)
        {
            var line = ReadLine(ref remaining);

            if(IsHeadingOf(line, version))
                return line;
        }

        return ReadOnlySpan<char>.Empty;
    }

    private static ReadOnlySpan<char> SectionBody(ReadOnlySpan<char> section)
    {
        var remaining = section;

        while(!remaining.IsEmpty)
        {
            var length = section.Length - remaining.Length;
            var line = ReadLine(ref remaining);

            if(line.StartsWith(HeadingPrefix, StringComparison.Ordinal))
                return section.Slice(0, length).Trim();
        }

        return section.Trim();
    }

    private static ReadOnlySpan<char> ReadLine(ref ReadOnlySpan<char> remaining)
    {
        var end = remaining.IndexOf('\n');
        var line = end < 0 ? remaining : remaining.Slice(0, end);

        remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

        return line;
    }

    private static bool IsHeadingOf(ReadOnlySpan<char> line, string version)
    {
        if(!line.StartsWith(HeadingPrefix, StringComparison.Ordinal))
            return false;

        var words = line.Slice(HeadingPrefix.Length).TrimStart(' ');
        var space = words.IndexOf(' ');
        var first = space < 0 ? words : words.Slice(0, space);

        return !first.IsEmpty && first.SequenceEqual(version.AsSpan());
    }

    private static DateOnly? DateOf(ReadOnlySpan<char> heading)
    {
        var words = heading.TrimEnd(' ');
        var last = words.Slice(words.LastIndexOf(' ') + 1);

        return DateOnly.TryParseExact(last, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }
}