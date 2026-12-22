using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Texts;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// Reads the text of an .editorconfig the way the compiler does and keeps the dotnet_diagnostic severity lines: keys
/// without regard to case, spaces around the separator (an equals sign or a colon), and a comment after the value
/// (# or ;) that is not part of the value.
/// </summary>
internal static class EditorConfigParser
{
    private static string DiagnosticPrefix { get; } = "dotnet_diagnostic.";
    private static string SeveritySuffix { get; } = ".severity";

    public static IReadOnlyList<EditorConfigSetting> Parse(string text)
    {
        var settings = new List<EditorConfigSetting>();
        var section = (EditorConfigSection)null;
        var commentAbove = (string)null;
        var lineNumber = 0;

        foreach(var line in TextPieces.PiecesOf(text, '\n'))
        {
            lineNumber++;

            if(TryReadSection(line.AsSpan(), out var name))
            {
                section = new EditorConfigSection(name.ToString(), lineNumber);
                commentAbove = null;
                continue;
            }

            var setting = ReadSetting(section, line, commentAbove, lineNumber);

            if(setting != null)
                settings.Add(setting);

            commentAbove = ReadComment(line);
        }

        return settings;
    }

    private static bool TryReadSection(ReadOnlySpan<char> line, out ReadOnlySpan<char> name)
    {
        line = line.TrimStart();
        name = default;

        if(line.IsEmpty || line[0] != '[')
            return false;

        var closingBracket = -1;

        for(var i = 1; i < line.Length; i++)
        {
            var character = line[i];

            if(IsCommentMark(character) && line[i - 1] != '\\')
                break;

            if(character == ']')
                closingBracket = i;
        }

        if(closingBracket <= 1)
            return false;

        name = line.Slice(1, closingBracket - 1).Trim();
        return true;
    }

    private static bool IsCommentMark(char character)
    {
        return character == '#' || character == ';';
    }

    private static string ReadComment(string line)
    {
        var trimmed = line.AsSpan().TrimStart();

        if(trimmed.IsEmpty || !IsCommentMark(trimmed[0]))
            return null;

        return trimmed.Slice(1).Trim().ToString();
    }

    private static EditorConfigSetting ReadSetting(EditorConfigSection section, string line, string commentAbove, int lineNumber)
    {
        if(section == null)
            return null;

        var text = line.AsSpan().TrimStart();

        if(text.IsEmpty || IsCommentMark(text[0]))
            return null;

        var separator = text.IndexOfAny('=', ':');

        if(separator < 0)
            return null;

        var key = text.Slice(0, separator).TrimEnd();

        if(!TryReadDiagnosticId(key, out var id))
            return null;

        var value = text.Slice(separator + 1);
        var commentStart = value.IndexOfAny('#', ';');
        var trailingComment = (string)null;

        if(commentStart >= 0)
        {
            trailingComment = value.Slice(commentStart + 1).Trim().ToString();
            value = value.Slice(0, commentStart);
        }

        return new EditorConfigSetting(id.ToString(), lineNumber)
        {
            Section = section.Name,
            Value = value.Trim().ToString(),
            TrailingComment = trailingComment,
            CommentAbove = commentAbove,
            Header = section.HeaderLine
        };
    }

    private static bool TryReadDiagnosticId(ReadOnlySpan<char> key, out ReadOnlySpan<char> id)
    {
        id = default;
        var delimiterLength = DiagnosticPrefix.Length + SeveritySuffix.Length;

        if(key.Length <= delimiterLength)
            return false;

        if(!key.StartsWith(DiagnosticPrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        if(!key.EndsWith(SeveritySuffix, StringComparison.OrdinalIgnoreCase))
            return false;

        var candidate = key.Slice(DiagnosticPrefix.Length, key.Length - delimiterLength);

        foreach(var character in candidate)
        {
            if(character == '-' || char.IsLetterOrDigit(character))
                continue;

            var category = char.GetUnicodeCategory(character);

            if(category != UnicodeCategory.NonSpacingMark && category != UnicodeCategory.ConnectorPunctuation)
                return false;
        }

        id = candidate;
        return true;
    }
}