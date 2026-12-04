using System;

namespace CF.Analysis.Build;

/// <summary>
/// The words MSBuild reads as a boolean, without regard to case.
/// </summary>
internal static class BuildBooleans
{
    /// <summary>Whether the text reads true: true, on, yes, !false, !off or !no.</summary>
    /// <param name="text">The text.</param>
    /// <returns>True when MSBuild reads it as true.</returns>
    public static bool IsTrue(string text)
    {
        return IsAny(text, "true", "on", "yes") || IsAny(text, "!false", "!off", "!no");
    }

    /// <summary>Whether the text reads false: false, off, no, !true, !on or !yes.</summary>
    /// <param name="text">The text.</param>
    /// <returns>True when MSBuild reads it as false.</returns>
    public static bool IsFalse(string text)
    {
        return IsAny(text, "false", "off", "no") || IsAny(text, "!true", "!on", "!yes");
    }

    private static bool IsAny(string text, string first, string second, string third)
    {
        return string.Equals(text, first, StringComparison.OrdinalIgnoreCase)
            || string.Equals(text, second, StringComparison.OrdinalIgnoreCase)
            || string.Equals(text, third, StringComparison.OrdinalIgnoreCase);
    }
}