using System;
using System.Globalization;
using System.IO;
using CF.Core.Ports;
using static CF.Core.Setup.DoctorTextPart;

namespace CF.Core.Setup;

/// <summary>Finds the root .editorconfig without invoking a language toolchain.</summary>
internal sealed class EditorConfigDoctorCheck : DoctorCheck
{
    private readonly IFileSystem _files;

    public EditorConfigDoctorCheck(IFileSystem files)
        : base("This repository", ".editorconfig is found", "find the repository root")
    {
        _files = files;
    }

    private static string Name { get; } = ".editorconfig";

    private static string SeveritySuffix { get; } = ".severity";

    protected override DoctorCheckResult Check(DoctorContext context)
    {
        var root = context.Repository.WorkFolder;
        var path = Path.Combine(root, Name);

        if(!_files.FileExists(path))
        {
            return Fail(new DoctorText("There is no ", CodeText(Name), " at the root of ", CodeText(Path.GetFileName(root)), "."),
                new DoctorText("Add the team's ", CodeText(Name), " at the repository root."));
        }

        var count = CountSeverityLines(_files.ReadAllText(path));

        return Pass(new DoctorText(count == 1 ? "At the root, with 1 line that sets a severity." : $"At the root, with {count} lines that set a severity."));
    }

    private static int CountSeverityLines(string text)
    {
        var count = 0;

        foreach(var line in DoctorExcerpt.ReadLines(text))
        {
            if(SetsSeverity(line.AsSpan()))
                count++;
        }

        return count;
    }

    private static bool SetsSeverity(ReadOnlySpan<char> line)
    {
        var separator = line.IndexOfAny('=', ':');

        if(separator < 0)
            return false;

        var key = line.Slice(0, separator).Trim();

        if(!HasSeverityKey(key))
            return false;

        var value = line.Slice(separator + 1);
        var comment = value.IndexOfAny('#', ';');

        if(comment >= 0)
            value = value.Slice(0, comment);

        return IsSeverity(value.Trim());
    }

    private static bool HasSeverityKey(ReadOnlySpan<char> key)
    {
        var prefixLength = key.Length - SeveritySuffix.Length;

        if(prefixLength <= 0 || !key.EndsWith(SeveritySuffix, StringComparison.OrdinalIgnoreCase))
            return false;

        foreach(var character in key.Slice(0, prefixLength))
        {
            if(character == '.' || character == '-' || char.IsLetterOrDigit(character))
                continue;

            var category = char.GetUnicodeCategory(character);

            if(category != UnicodeCategory.ConnectorPunctuation && category != UnicodeCategory.NonSpacingMark)
                return false;
        }

        return true;
    }

    private static bool IsSeverity(ReadOnlySpan<char> value)
    {
        return value.Equals("error", StringComparison.OrdinalIgnoreCase)
            || value.Equals("warning", StringComparison.OrdinalIgnoreCase)
            || value.Equals("suggestion", StringComparison.OrdinalIgnoreCase)
            || value.Equals("silent", StringComparison.OrdinalIgnoreCase)
            || value.Equals("none", StringComparison.OrdinalIgnoreCase)
            || value.Equals("default", StringComparison.OrdinalIgnoreCase)
            || value.Equals("refactoring", StringComparison.OrdinalIgnoreCase);
    }
}