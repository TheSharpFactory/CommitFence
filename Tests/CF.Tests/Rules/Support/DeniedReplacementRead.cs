using System;

namespace CF.Tests.Rules.Support;

/// <summary>
/// Refuses the read of the replacement a settings store wrote, as a file that cannot be opened does.
/// </summary>
internal static class DeniedReplacementRead
{
    public static void AfterRead(string path, string text)
    {
        if(SettingsReplacement.IsReadOf(path))
            throw new UnauthorizedAccessException("The replacement cannot be read.");
    }
}