using System;
using System.Collections.Generic;
using CF.App.Review;

namespace CF.App.Parts;

/// <summary>The command a developer can copy after writing a file that belongs in the repository.</summary>
internal sealed class SetupNextStep
{
    public SetupNextStep(SetupNextStepParts parts)
    {
        Lead = $"Commit and share {parts.Path}";
        Detail = " " + parts.Detail;
        var plainPath = IsPlainPath(parts.Path);
        var pathArgument = plainPath ? parts.Path : $"'{parts.Path.Replace("'", "'\"'\"'", StringComparison.Ordinal)}'";
        var rootArgument = $"\"{EscapeRoot(parts.WorktreeRoot)}\"";
        var git = plainPath ? new string[] { "git", "-C", rootArgument } : new string[] { "git", "-C", rootArgument, "--literal-pathspecs" };

        AddWords = BuildAddWords(git, plainPath, pathArgument);
        CommitWords = BuildCommitWords(git, parts.Message, pathArgument);
        Command = $"{string.Join(' ', AddWords)} && {string.Join(' ', CommitWords)}";
        Copy = new CopyButtonViewModel(new CopyButtonParts
        {
            Label = "Copy",
            Text = CopyCommand,
            Clipboard = parts.Clipboard,
            SpokenName = "Copy the git command"
        });
    }

    private string CopyCommand()
    {
        return Command;
    }

    private static bool IsPlainPath(string path)
    {
        if(path.StartsWith('-'))
            return false;

        foreach(var character in path)
        {
            if(!char.IsAsciiLetterOrDigit(character) && character != '.' && character != '/' && character != '_' && character != '-')
                return false;
        }

        return true;
    }

    private static List<string> BuildAddWords(string[] git, bool plainPath, string pathArgument)
    {
        var words = new List<string>(git);

        words.Add("add");
        if(!plainPath)
            words.Add("--");

        words.Add(pathArgument);
        return words;
    }

    private static List<string> BuildCommitWords(string[] git, string message, string pathArgument)
    {
        var words = new List<string>(git);

        words.Add("commit");
        words.Add("-m");
        AddSpaceSeparatedWords(words, $"\"{message}\"");
        words.Add("--");
        words.Add(pathArgument);
        return words;
    }

    private static void AddSpaceSeparatedWords(List<string> words, string text)
    {
        var remaining = text.AsSpan();

        while(true)
        {
            var space = remaining.IndexOf(' ');

            if(space < 0)
            {
                words.Add(remaining.ToString());
                return;
            }

            words.Add(remaining.Slice(0, space).ToString());
            remaining = remaining.Slice(space + 1);
        }
    }

    private static string EscapeRoot(string root)
    {
        // Use PowerShell on Windows and POSIX shell quoting elsewhere.
        if(OperatingSystem.IsWindows())
            return root.Replace('\\', '/').Replace("`", "``", StringComparison.Ordinal).Replace("$", "`$", StringComparison.Ordinal);

        return root.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("$", "\\$", StringComparison.Ordinal).Replace("`", "\\`", StringComparison.Ordinal);
    }

    public string Lead { get; }

    public string Detail { get; }

    public IReadOnlyList<string> AddWords { get; }
    public IReadOnlyList<string> CommitWords { get; }
    public string Command { get; }

    public CopyButtonViewModel Copy { get; }
}