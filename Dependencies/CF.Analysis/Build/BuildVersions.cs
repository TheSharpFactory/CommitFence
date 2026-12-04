using System;

namespace CF.Analysis.Build;

/// <summary>
/// Reads and compares versions as the version functions of MSBuild do: a leading v is dropped, a suffix after - or + is
/// left out, and a missing part counts as 0.
/// </summary>
internal static class BuildVersions
{
    /// <summary>
    /// The version in a text such as 11.0, v4.7.2 or 9.0.100-preview.1.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The version with four parts; null when the text is not one.</returns>
    public static Version Read(string text)
    {
        var rest = text.AsSpan().Trim();

        if(rest.Length > 0 && (rest[0] == 'v' || rest[0] == 'V'))
            rest = rest.Slice(1);

        var suffix = rest.IndexOfAny('-', '+');

        if(suffix >= 0)
            rest = rest.Slice(0, suffix);

        if(int.TryParse(rest, out var major))
            return new Version(major, 0, 0, 0);

        if(!Version.TryParse(rest, out var version))
            return null;

        return new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
    }

    /// <summary>
    /// The answer of one version function of MSBuild, such as VersionGreaterThanOrEquals.
    /// </summary>
    /// <param name="function">The name of the function, without regard to case as MSBuild reads it.</param>
    /// <param name="left">The first version.</param>
    /// <param name="right">The second version.</param>
    /// <returns>True or False as MSBuild writes them; null when the function is not one of them or a version cannot be read.</returns>
    public static string Compare(string function, string left, string right)
    {
        var first = Read(left);
        var second = Read(right);

        if(first == null || second == null)
            return null;

        var order = first.CompareTo(second);
        var holds = (bool?)null;

        if(Is(function, "VersionEquals"))
        {
            holds = order == 0;
        }
        else if(Is(function, "VersionNotEquals"))
        {
            holds = order != 0;
        }
        else if(Is(function, "VersionLessThan"))
        {
            holds = order < 0;
        }
        else if(Is(function, "VersionLessThanOrEquals"))
        {
            holds = order <= 0;
        }
        else if(Is(function, "VersionGreaterThan"))
        {
            holds = order > 0;
        }
        else if(Is(function, "VersionGreaterThanOrEquals"))
        {
            holds = order >= 0;
        }

        if(!holds.HasValue)
            return null;

        return holds.Value ? bool.TrueString : bool.FalseString;
    }

    // MSBuild reads the names of its functions without regard to case
    private static bool Is(string function, string name)
    {
        return string.Equals(function, name, StringComparison.OrdinalIgnoreCase);
    }
}