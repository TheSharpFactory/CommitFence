using System;
using System.IO;
using CF.Core.Rules.Settings;

namespace CF.Tests.Rules.Support;

/// <summary>
/// The replacement a settings store writes beside the settings file and reads back before it puts it in place: the moment
/// the tests use to change the settings file as another program would.
/// </summary>
internal static class SettingsReplacement
{
    public static bool IsReadOf(string path)
    {
        return path.EndsWith(".new", StringComparison.Ordinal);
    }

    public static string SettingsPathBeside(string path)
    {
        return Path.Combine(Path.GetDirectoryName(path), SettingsFileName.Default);
    }
}