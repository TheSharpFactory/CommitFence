using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// Reads the text of an .editorconfig the way the compiler does and keeps the dotnet_diagnostic severity lines: keys
/// without regard to case, spaces around the separator (an equals sign or a colon), and a comment after the value
/// (# or ;) that is not part of the value.
/// </summary>
internal static partial class EditorConfigParser
{
    private static readonly SearchValues<char> _commentMarks = SearchValues.Create("#;");

    [GeneratedRegex(@"^\s*\[(([^#;]|\\#|\\;)+)\]")]
    private static partial Regex SectionHeader();

    [GeneratedRegex(@"^\s*([\w\.\-]+)\s*[=:]\s*(.*?)\s*$")]
    private static partial Regex Property();

    [GeneratedRegex(@"^dotnet_diagnostic\.(?<id>[^.\s]+)\.severity$", RegexOptions.IgnoreCase)]
    private static partial Regex SeverityKey();

    public static IReadOnlyList<EditorConfigSetting> Parse(string text)
    {
        var settings = new List<EditorConfigSetting>();
        EditorConfigSection section = null;
        string commentAbove = null;
        var lineNumber = 0;
        var remaining = text.AsSpan();

        while(true)
        {
            var end = remaining.IndexOf('\n');
            var raw = end < 0 ? remaining : remaining.Slice(0, end);

            lineNumber++;

            var line = raw.TrimEnd('\r').ToString();
            var header = SectionHeader().Match(line);

            if(header.Success)
                section = new EditorConfigSection(header.Groups[1].Value.Trim(), lineNumber);

            var setting = header.Success ? null : ReadSetting(section, line, commentAbove, lineNumber);

            if(setting != null)
                settings.Add(setting);

            commentAbove = ReadComment(line);

            if(end < 0)
                break;

            remaining = remaining.Slice(end + 1);
        }

        return settings;
    }

    private static string ReadComment(string line)
    {
        var trimmed = line.AsSpan().Trim();

        if(trimmed.Length == 0 || (trimmed[0] != '#' && trimmed[0] != ';'))
            return null;

        return trimmed.Slice(1).Trim().ToString();
    }

    private static bool IsComment(string line)
    {
        var trimmed = line.AsSpan().TrimStart();

        return trimmed.Length > 0 && (trimmed[0] == '#' || trimmed[0] == ';');
    }

    private static EditorConfigSetting ReadSetting(EditorConfigSection section, string line, string commentAbove, int lineNumber)
    {
        if(section == null || IsComment(line))
            return null;

        var property = Property().Match(line);
        var key = SeverityKey().Match(property.Success ? property.Groups[1].Value : string.Empty);

        if(!key.Success)
            return null;

        var id = key.Groups["id"].Value;
        var value = property.Groups[2].Value;
        var commentStart = value.AsSpan().IndexOfAny(_commentMarks);

        if(commentStart < 0)
            return new EditorConfigSetting(id, lineNumber) { Section = section.Name, Value = value, CommentAbove = commentAbove, Header = section.HeaderLine };

        var text = value.AsSpan();

        return new EditorConfigSetting(id, lineNumber)
        {
            Section = section.Name,
            Value = text.Slice(0, commentStart).TrimEnd().ToString(),
            TrailingComment = text.Slice(commentStart + 1).Trim().ToString(),
            CommentAbove = commentAbove,
            Header = section.HeaderLine
        };
    }
}