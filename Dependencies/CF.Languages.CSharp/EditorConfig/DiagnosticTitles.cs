using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CF.Core.Ports;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// The titles of the analyzer and style rules, read from the two files the installed SDK carries: a comment above each
/// rule, such as "# CA1000: Do not declare static members on generic types". Nothing is kept on disk.
/// </summary>
internal sealed class DiagnosticTitles
{
    private static string AnalysisLevelPrefix { get; } = "analysislevel_";
    private static string AnalysisLevelSuffix { get; } = "_all.globalconfig";
    private readonly Dictionary<string, string> _titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The titles of an SDK folder; none when the folder is missing or lacks the files.
    /// </summary>
    public static DiagnosticTitles Load(IFileSystem fileSystem, string sdkFolder)
    {
        var titles = new DiagnosticTitles();

        if(sdkFolder == null)
            return titles;

        var sdk = Path.Combine(sdkFolder, "Sdks", "Microsoft.NET.Sdk");

        titles.AddFrom(ReadText(fileSystem, NewestAnalysisLevelFile(fileSystem, Path.Combine(sdk, "analyzers", "build", "config"))));
        titles.AddFrom(ReadText(fileSystem, Path.Combine(sdk, "codestyle", "cs", "build", "config", "analysislevelstyle_all.globalconfig")));

        return titles;
    }

    /// <summary>
    /// The title of the rule, or nothing when the SDK does not give one.
    /// </summary>
    public string Find(string id)
    {
        return _titles.TryGetValue(id, out var title) ? title : null;
    }

    private static string NewestAnalysisLevelFile(IFileSystem fileSystem, string configFolder)
    {
        try
        {
            var bestFile = (string)null;
            var bestLevel = int.MinValue;

            foreach(var path in fileSystem.FindFiles(configFolder, ".globalconfig", new List<string>()))
            {
                if(!TryReadAnalysisLevel(Path.GetFileName(path.AsSpan()), out var level))
                    continue;

                if(bestFile == null || level > bestLevel)
                {
                    bestLevel = level;
                    bestFile = path;
                }
            }

            return bestFile;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool TryReadAnalysisLevel(ReadOnlySpan<char> fileName, out int level)
    {
        level = 0;
        var length = fileName.Length - AnalysisLevelPrefix.Length - AnalysisLevelSuffix.Length;

        var hasExpectedName = fileName.StartsWith(AnalysisLevelPrefix, StringComparison.OrdinalIgnoreCase)
            && fileName.EndsWith(AnalysisLevelSuffix, StringComparison.OrdinalIgnoreCase);

        if(length <= 0 || !hasExpectedName)
            return false;

        var digits = fileName.Slice(AnalysisLevelPrefix.Length, length);

        return !digits.ContainsAnyExceptInRange('0', '9')
            && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out level);
    }

    private static string ReadText(IFileSystem fileSystem, string path)
    {
        if(path == null)
            return null;

        try
        {
            return fileSystem.ReadAllText(path);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void AddFrom(string text)
    {
        if(text == null)
            return;

        var remaining = text.AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

            var trimmed = line.Trim();

            if(!trimmed.StartsWith('#'))
                continue;

            var comment = trimmed.Slice(1).TrimStart();
            var idLength = CommentTitle.ReadIdLength(comment);

            if(idLength == 0)
                continue;

            var title = CommentTitle.Clean(comment.Slice(idLength + 1));

            if(title != null)
                _titles[comment.Slice(0, idLength).ToString()] = title;
        }
    }
}