using System;

namespace CF.Cli.Console;

/// <summary>
/// One folder of this machine, written with one kind of separator, and what a report says in its place. The texts looked for
/// are built once, because every message of a report is searched for every folder.
/// </summary>
internal readonly struct SarifRootReplacement
{
    private readonly string _beforeSlash;
    private readonly string _beforeBackslash;
    private readonly string _alone;
    private readonly string _whenFollowed;
    private readonly string _whenAlone;

    public SarifRootReplacement(string folder, string whenFollowed, string whenAlone)
    {
        _beforeSlash = folder + "/";
        _beforeBackslash = folder + "\\";
        _alone = folder;
        _whenFollowed = whenFollowed;
        _whenAlone = whenAlone;
    }

    /// <summary>The text without the folder: as the start of a longer path first, then alone. A text without the folder is given back as it is.</summary>
    public string ApplyTo(string text, StringComparison comparison)
    {
        return text.Replace(_beforeSlash, _whenFollowed, comparison)
            .Replace(_beforeBackslash, _whenFollowed, comparison)
            .Replace(_alone, _whenAlone, comparison);
    }
}