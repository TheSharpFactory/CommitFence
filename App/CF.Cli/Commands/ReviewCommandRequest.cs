namespace CF.Cli.Commands;

/// <summary>
/// What a review command was asked for: the arguments it was given and the settings file it reads.
/// </summary>
internal sealed class ReviewCommandRequest
{
    /// <summary>The arguments after the word review.</summary>
    public ReviewArguments Arguments { get; init; }

    /// <summary>The full path of the settings file; for a review of changes, null when none was given and the tree's own is read.</summary>
    public string SettingsPath { get; init; }
}