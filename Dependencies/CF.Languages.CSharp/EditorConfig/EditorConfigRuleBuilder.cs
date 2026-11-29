using System;
using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// Builds one <see cref="FileRule" /> from the settings that share a diagnostic ID in a repository's .editorconfig.
/// </summary>
internal sealed class EditorConfigRuleBuilder
{
    private readonly Dictionary<string, SectionPattern> _patterns;
    private readonly CSharpFileSet _files;
    private readonly DiagnosticTitles _titles;
    private readonly IReadOnlyList<string> _lines;

    public EditorConfigRuleBuilder(
        Dictionary<string, SectionPattern> patterns,
        CSharpFileSet files,
        DiagnosticTitles titles,
        IReadOnlyList<string> lines)
    {
        _patterns = patterns;
        _files = files;
        _titles = titles;
        _lines = lines;
    }

    public FileRule Build(IReadOnlyList<EditorConfigSetting> settings, string fileName)
    {
        var main = (FileRulePlace)null;
        var exceptions = new List<FileRulePlace>();
        var primary = FindPrimary(settings);

        foreach(var setting in settings)
        {
            if(primary != null && setting.Line < primary.Line)
                continue;

            var pattern = _patterns[setting.Section];
            var place = new FileRulePlace(setting.Section, setting.Line)
            {
                Setting = setting.Value,
                State = FileRulePlace.StateOf(setting.Value),
                Lines = Excerpt(_lines, setting.Header, setting.Line),
                Matches = pattern.Matches
            };

            if(setting == primary)
            {
                main = place;
            }
            else if(main == null || IsDifferentSetting(main, place) || (exceptions.Count > 0 && _files.Overlaps(pattern, exceptions)))
            {
                exceptions.Add(place);
            }
        }

        var named = primary != null ? primary : settings[0];
        var analyzerTitle = _titles.Find(named.Id);
        var title = ResolveTitle(analyzerTitle, named);

        // A missing title is not evidence that nothing checks the ID: the compiler's own IDs are never titled, and an
        // analyzer package of the build may report others.
        var undescribed = analyzerTitle == null && !IsCompilerId(named.Id);

        return new FileRule
        {
            Id = named.Id,
            Title = title,
            File = fileName,
            Language = "C#",
            Main = main,
            Exceptions = exceptions,
            IsUndescribed = undescribed
        };
    }

    private EditorConfigSetting FindPrimary(IReadOnlyList<EditorConfigSetting> settings)
    {
        var primary = (EditorConfigSetting)null;

        foreach(var setting in settings)
        {
            if(CSharpFileSet.NamesAll(_patterns[setting.Section]))
                primary = setting;
        }

        return primary;
    }

    private static string ResolveTitle(string analyzerTitle, EditorConfigSetting named)
    {
        if(analyzerTitle != null)
            return analyzerTitle;

        var trailing = CommentTitle.From(named.TrailingComment);

        if(trailing != null)
            return trailing;

        return CommentTitle.From(named.CommentAbove);
    }

    private static bool IsCompilerId(string id)
    {
        return id.Length > 2
            && id.StartsWith("CS", StringComparison.OrdinalIgnoreCase)
            && !id.AsSpan(2).ContainsAnyExceptInRange('0', '9');
    }

    private static bool IsDifferentSetting(FileRulePlace main, FileRulePlace place)
    {
        if(main.State == FileRuleState.On || place.State == FileRuleState.On)
            return !string.Equals(main.Setting, place.Setting, StringComparison.OrdinalIgnoreCase);

        return main.State != place.State;
    }

    private static List<FileLine> Excerpt(IReadOnlyList<string> lines, int header, int setting)
    {
        var excerpt = new List<FileLine>();

        if(setting - header > 3)
        {
            excerpt.Add(new FileLine(header, lines[header - 1]));
            excerpt.Add(new FileLine(setting, lines[setting - 1]));
            return excerpt;
        }

        for(var number = header; number <= setting; number++)
        {
            excerpt.Add(new FileLine(number, lines[number - 1]));
        }

        return excerpt;
    }
}