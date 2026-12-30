using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CF.Cli.Commands;
using CF.Core.Collections;
using CF.Core.Review;
using CF.Core.Texts;

namespace CF.Cli.Console;

/// <summary>
/// What a report may say about places: a file is named by the repository-relative path the review gave it, and the text
/// of the build or of git loses every absolute path, so nothing of the machine is left in a report that a build server
/// keeps or uploads.
/// </summary>
internal sealed class SarifPaths
{
    public static string OtherPlace { get; } = "<path>";

    private static string SourceRoot { get; } = "%SRCROOT%";
    private static char Backslash { get; } = (char)92;

    // case counts as it does on the system: only a path of this machine's own folders is compared here, never a file of the review
    private static readonly StringComparison _comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    // in the order in which they are applied: the repository, then every other root, each with '/' and then with backslashes
    private readonly SarifRootReplacement[] _replacements;

    private SarifPaths(string repositoryRoot, IReadOnlyList<string> otherRoots)
    {
        var insideOther = OtherPlace + "/";

        _replacements = new SarifRootReplacement[2 * (otherRoots.Count + 1)];
        _replacements[0] = new SarifRootReplacement(repositoryRoot, string.Empty, SourceRoot);
        _replacements[1] = new SarifRootReplacement(repositoryRoot.Replace('/', Backslash), string.Empty, SourceRoot);

        for(var i = 0; i < otherRoots.Count; i++)
        {
            var folder = otherRoots[i];
            var place = 2 * (i + 1);

            _replacements[place] = new SarifRootReplacement(folder, insideOther, OtherPlace);
            _replacements[place + 1] = new SarifRootReplacement(folder.Replace('/', Backslash), insideOther, OtherPlace);
        }
    }

    /// <summary>The paths of this review: the repository's work folder when git was used, otherwise the given folder.</summary>
    public static SarifPaths Of(ReviewResult result, string fallbackRepositoryFolder, CommandEnvironment environment)
    {
        var root = fallbackRepositoryFolder;

        if(result.Repository != null && result.Repository.WorkFolder != null)
            root = result.Repository.WorkFolder;

        var programParent = Path.GetDirectoryName(environment.ProgramPath);

        if(programParent == null)
            programParent = string.Empty;

        var others = new List<string> { environment.CurrentFolder, environment.ProgramFolder, programParent, Path.GetTempPath() };

        if(result.Repository != null)
            others.Add(result.Repository.GitDirectory);

        return new SarifPaths(Normalize(root), LongestFirst(others));
    }

    /// <summary>
    /// The folders as a path is compared with them: each normalized, the lone separators left out, the longest first so
    /// that a folder inside another is taken out whole.
    /// </summary>
    private static List<string> LongestFirst(List<string> folders)
    {
        var normalized = new List<string>();

        foreach(var folder in folders)
        {
            var form = Normalize(folder);

            if(form.Length > 1)
                normalized.Add(form);
        }

        StableSort.Sort(normalized, CompareLongerFirst);

        return normalized;
    }

    private static int CompareLongerFirst(string left, string right)
    {
        return right.Length.CompareTo(left.Length);
    }

    /// <summary>
    /// The path of a file as a URI relative to the repository, with '/' separators and every part percent-encoded, or null
    /// when the file is not given relative to the repository. The review's paths come as git gives them, so a backslash is
    /// a character of a name and is never read as a separator, and no path is compared with the folder of this machine.
    /// </summary>
    public static string RelativeUri(string file)
    {
        if(IsAbsolute(file))
            return null;

        var parts = new List<string>();
        var remaining = file.AsSpan();

        while(remaining.Length > 0)
        {
            var part = TextPieces.TakeNext(ref remaining, '/');

            if(part.Length > 0 && !part.SequenceEqual("."))
                parts.Add(part.ToString());
        }

        if(parts.Count == 0 || parts.Contains(".."))
            return null;

        var escaped = new List<string>();

        foreach(var part in parts)
        {
            escaped.Add(Uri.EscapeDataString(part));
        }

        return string.Join('/', escaped);
    }

    /// <summary>
    /// Text that came from the build or from git: the repository's folder is the start of a path, and every other absolute
    /// path, quoted or not, with spaces in it or not, is replaced by a word.
    /// </summary>
    public string Clean(string text)
    {
        return SarifPathRedactor.Redact(CleanAuthored(text));
    }

    /// <summary>
    /// Text the team wrote (a rule's title and message, the reason of an allow comment): only the folders of this machine
    /// are taken out, because a path that is part of the team's words is theirs to write.
    /// </summary>
    public string CleanAuthored(string text)
    {
        var cleaned = text;

        for(var i = 0; i < _replacements.Length; i++)
        {
            cleaned = _replacements[i].ApplyTo(cleaned, _comparison);
        }

        return cleaned;
    }

    private static bool IsAbsolute(string file)
    {
        if(file.StartsWith('/') || file.StartsWith(@"\\", StringComparison.Ordinal))
            return true;

        return file.Length > 1 && char.IsAsciiLetter(file[0]) && file[1] == ':';
    }

    private static string Normalize(string folder)
    {
        var builder = new StringBuilder(folder.Replace(Backslash, '/'));

        while(builder.Length > 1 && builder[builder.Length - 1] == '/')
            builder.Length--;

        return builder.ToString();
    }
}