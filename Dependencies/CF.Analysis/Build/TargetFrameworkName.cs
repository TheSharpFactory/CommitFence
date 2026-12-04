using System;
using System.Runtime.Versioning;

namespace CF.Analysis.Build;

/// <summary>
/// The kind and version of framework a target framework names, as the SDK infers them: net11.0 is .NETCoreApp 11.0,
/// netstandard2.0 is .NETStandard 2.0, net48 is .NETFramework 4.8. A platform after a hyphen is left out.
/// </summary>
internal static class TargetFrameworkName
{
    private static string CoreApp { get; } = ".NETCoreApp";

    private static string Standard { get; } = ".NETStandard";

    private static string Framework { get; } = ".NETFramework";

    private static string CoreAppPrefix { get; } = "netcoreapp";

    private static string StandardPrefix { get; } = "netstandard";

    private static string NetPrefix { get; } = "net";

    private static int FirstCoreAppNamedNet { get; } = 5;

    /// <summary>
    /// The framework a target framework names.
    /// </summary>
    /// <param name="targetFramework">The target framework, such as net11.0.</param>
    /// <returns>The kind and version; null when the name is not one the SDK infers so.</returns>
    public static FrameworkName Of(string targetFramework)
    {
        var name = targetFramework.AsSpan().Trim();
        var dash = name.IndexOf('-');

        if(dash >= 0)
            name = name.Slice(0, dash);

        if(name.StartsWith(CoreAppPrefix, StringComparison.OrdinalIgnoreCase))
            return Named(CoreApp, DottedVersion(name.Slice(CoreAppPrefix.Length)));

        if(name.StartsWith(StandardPrefix, StringComparison.OrdinalIgnoreCase))
            return Named(Standard, DottedVersion(name.Slice(StandardPrefix.Length)));

        if(!name.StartsWith(NetPrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        var rest = name.Slice(NetPrefix.Length);

        if(rest.Contains('.'))
        {
            var version = DottedVersion(rest);

            return Named(version != null && version.Major >= FirstCoreAppNamedNet ? CoreApp : Framework, version);
        }

        return Named(Framework, DigitVersion(rest));
    }

    private static FrameworkName Named(string identifier, Version version)
    {
        if(version == null)
            return null;

        return new FrameworkName(identifier, version);
    }

    private static Version DottedVersion(ReadOnlySpan<char> text)
    {
        if(Version.TryParse(text, out var version))
            return version;

        return null;
    }

    // net48 is 4.8 and net472 is 4.7.2: each digit is one part
    private static Version DigitVersion(ReadOnlySpan<char> text)
    {
        if(text.Length < 2 || text.Length > 4)
            return null;

        var parts = new int[text.Length];

        for(var i = 0; i < text.Length; i++)
        {
            if(!char.IsAsciiDigit(text[i]))
                return null;

            parts[i] = text[i] - '0';
        }

        if(parts.Length == 2)
            return new Version(parts[0], parts[1]);

        if(parts.Length == 3)
            return new Version(parts[0], parts[1], parts[2]);

        return new Version(parts[0], parts[1], parts[2], parts[3]);
    }
}