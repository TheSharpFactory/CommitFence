using System.Text;
using System.Text.RegularExpressions;
using CF.Cli.Commands;
using CF.Core.Review;

namespace CF.Cli.Console;

/// <summary>
/// What a report may say about places: the repository's own folder becomes the start of every path, so a path is
/// relative to it, and any other folder of this machine is replaced by a word. Nothing of the machine is left in a
/// report that a build server keeps or uploads.
/// </summary>
internal sealed partial class SarifPaths
{
    public const string OtherPlace = "(local folder)";

    private const string _sourceRoot = "%SRCROOT%";
    private const char _backslash = (char)92;

    private readonly string _repositoryRoot;
    private readonly IReadOnlyList<string> _otherRoots;

    private SarifPaths(string repositoryRoot, IReadOnlyList<string> otherRoots)
    {
        _repositoryRoot = repositoryRoot;
        _otherRoots = otherRoots;
    }

    /// <summary>The paths of this review: the repository's work folder when git was used, otherwise the given folder.</summary>
    public static SarifPaths Of(ReviewResult result, string fallbackRepositoryFolder, CommandEnvironment environment)
    {
        var root = result.Repository?.WorkFolder ?? fallbackRepositoryFolder;
        var others = new List<string> { environment.CurrentFolder, environment.ProgramFolder, Path.GetDirectoryName(environment.ProgramPath) ?? string.Empty, Path.GetTempPath() };
        if(result.Repository != null)
            others.Add(result.Repository.GitDirectory);

        return new SarifPaths(Normalize(root), others.Select(Normalize).Where(folder => folder.Length > 1).OrderByDescending(folder => folder.Length).ToList());
    }

    /// <summary>
    /// The path of a file as a repository-relative URI with '/' separators and every part percent-encoded, or null
    /// when the file lies outside the repository.
    /// </summary>
    public string? RelativeUri(string file)
    {
        var path = file.Replace(_backslash, '/');
        if(Path.IsPathRooted(file) || (path.Length > 1 && path[1] == ':'))
        {
            var normalized = Normalize(path);
            if(!normalized.StartsWith(_repositoryRoot + "/", StringComparison.OrdinalIgnoreCase))
                return null;

            path = normalized[(_repositoryRoot.Length + 1)..];
        }

        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries).Where(part => part != ".").ToList();
        return parts.Contains("..") ? null : string.Join('/', parts.Select(Uri.EscapeDataString));
    }

    /// <summary>A sentence of the review with the machine's folders taken out: the repository's folder is the start of a path.</summary>
    public string Clean(string text)
    {
        var cleaned = Replace(text, _repositoryRoot, string.Empty, _sourceRoot);
        foreach(var folder in _otherRoots)
            cleaned = Replace(cleaned, folder, OtherPlace + "/", OtherPlace);

        cleaned = WindowsPath().Replace(cleaned, OtherPlace);
        return UnixPath().Replace(cleaned, OtherPlace);
    }

    private static string Replace(string text, string folder, string whenFollowed, string whenAlone)
    {
        var result = text;
        foreach(var form in new[] { folder, folder.Replace('/', _backslash) })
        {
            result = result.Replace(form + "/", whenFollowed, StringComparison.OrdinalIgnoreCase)
                .Replace(form + _backslash, whenFollowed, StringComparison.OrdinalIgnoreCase)
                .Replace(form, whenAlone, StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    private static string Normalize(string folder)
    {
        var builder = new StringBuilder(folder.Replace(_backslash, '/'));
        while(builder.Length > 1 && builder[^1] == '/')
            builder.Length--;

        return builder.ToString();
    }

    [GeneratedRegex(@"(?<!\w)[A-Za-z]:[\\/][^\s""'<>|*?)\]]*|\\\\[^\s""'<>|*?)\]]+")]
    private static partial Regex WindowsPath();

    [GeneratedRegex(@"(?<![\w.:/])/(?:home|Users|tmp|var|private|mnt|opt|root|usr|etc|Volumes)/[^\s""'<>)\]]*")]
    private static partial Regex UnixPath();
}
