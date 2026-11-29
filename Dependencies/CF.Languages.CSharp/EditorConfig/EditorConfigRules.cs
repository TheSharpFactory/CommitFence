using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Ports;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// The rules the .editorconfig in the top folder of the repository sets for the compiler: its dotnet_diagnostic severity
/// lines, applied in the file's order, with titles from the installed SDK.
/// </summary>
/// <remarks>
/// Limits, stated and not silent: .editorconfig files in sub-folders and other ways of configuring diagnostics
/// (.globalconfig files, category settings, the :severity suffix of style options) are not read.
/// </remarks>
internal sealed class EditorConfigRules : IRepositoryRules
{
    private static string LanguageId { get; } = "csharp";
    private static string FileName { get; } = ".editorconfig";

    private static readonly IReadOnlyList<string> _skippedFolders = new List<string> { ".git", "bin", "obj", "node_modules" };

    private readonly IFileSystem _fileSystem;
    private readonly SdkFolder _sdkFolder;

    public EditorConfigRules(IFileSystem fileSystem, DotnetTool dotnet)
    {
        _fileSystem = fileSystem;
        _sdkFolder = new SdkFolder(dotnet);
    }

    public FileRuleListing Read(string repositoryFolder)
    {
        var notes = new List<string>();
        var text = ReadText(Path.Combine(repositoryFolder, FileName));

        AddSubFolderNote(notes, repositoryFolder);
        if(text == null)
        {
            notes.Insert(0, $"There is no {FileName} in this repository.");
            return new FileRuleListing(LanguageId, null, new List<FileRule>(), notes);
        }

        var files = new CSharpFileSet(_fileSystem, repositoryFolder);
        var patterns = new Dictionary<string, SectionPattern>(StringComparer.Ordinal);
        var settings = EditorConfigParser.Parse(text);
        var seenSections = new HashSet<string>(StringComparer.Ordinal);

        foreach(var setting in settings)
        {
            if(!seenSections.Add(setting.Section))
                continue;

            var pattern = new SectionPattern(setting.Section);

            if(files.Matches(pattern))
                patterns.Add(setting.Section, pattern);
        }

        var titles = patterns.Count == 0 ? new DiagnosticTitles() : DiagnosticTitles.Load(_fileSystem, _sdkFolder.Find(repositoryFolder));
        var lines = FileLines(text);
        var builder = new EditorConfigRuleBuilder(patterns, files, titles, lines);
        var grouped = GroupByRuleId(settings, patterns);
        var rules = new List<FileRule>(grouped.Count);

        foreach(var group in grouped)
        {
            rules.Add(builder.Build(group, FileName));
        }

        StableSort.Sort(rules, CompareById);
        return new FileRuleListing(LanguageId, FileName, rules, notes);
    }

    private static List<List<EditorConfigSetting>> GroupByRuleId(IReadOnlyList<EditorConfigSetting> settings, Dictionary<string, SectionPattern> patterns)
    {
        var byId = new Dictionary<string, List<EditorConfigSetting>>(StringComparer.OrdinalIgnoreCase);
        var groups = new List<List<EditorConfigSetting>>();

        foreach(var setting in settings)
        {
            if(!patterns.ContainsKey(setting.Section))
                continue;

            if(!byId.TryGetValue(setting.Id, out var group))
            {
                group = new List<EditorConfigSetting>();
                byId.Add(setting.Id, group);
                groups.Add(group);
            }

            group.Add(setting);
        }

        return groups;
    }

    private static int CompareById(FileRule left, FileRule right)
    {
        return string.CompareOrdinal(left.Id, right.Id);
    }

    private string ReadText(string path)
    {
        try
        {
            return _fileSystem.ReadAllText(path);
        }
        catch(Exception exception) when(exception is FileNotFoundException || exception is DirectoryNotFoundException)
        {
            return null;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            throw new RepositoryRulesException($"The {FileName} of this repository cannot be read: {exception.Message}");
        }
    }

    private static List<string> FileLines(string text)
    {
        var lines = new List<string>();
        var remaining = text.AsSpan();

        while(true)
        {
            var end = remaining.IndexOf('\n');

            if(end < 0)
            {
                lines.Add(remaining.TrimEnd('\r').ToString());
                break;
            }

            lines.Add(remaining.Slice(0, end).TrimEnd('\r').ToString());
            remaining = remaining.Slice(end + 1);
        }

        if(lines.Count > 0 && lines[lines.Count - 1].Length == 0)
            lines.RemoveAt(lines.Count - 1);

        return lines;
    }

    private void AddSubFolderNote(List<string> notes, string repositoryFolder)
    {
        var topFile = Path.GetFullPath(Path.Combine(repositoryFolder, FileName));
        var count = 0;

        foreach(var path in _fileSystem.FindFiles(repositoryFolder, FileName, _skippedFolders))
        {
            if(string.CompareOrdinal(Path.GetFileName(path), FileName) == 0 && string.CompareOrdinal(Path.GetFullPath(path), topFile) != 0)
                count++;
        }

        if(count > 0)
            notes.Add($"{count} {FileName} {(count == 1 ? "file" : "files")} in sub-folders {(count == 1 ? "is" : "are")} not read.");
    }
}