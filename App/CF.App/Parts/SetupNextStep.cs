using System;
using System.Collections.Generic;
using System.Linq;
using CF.App.Review;

namespace CF.App.Parts;

/// <summary>The command a developer can copy after writing a file that belongs in the repository.</summary>
internal sealed class SetupNextStep
{
    public SetupNextStep(SetupNextStepParts parts)
    {
        Lead = $"Commit and share {parts.Path}";
        Detail = " " + parts.Detail;
        var plainPath = parts.Path.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '/' or '_' or '-')
            && !parts.Path.StartsWith('-');
        var pathArgument = plainPath ? parts.Path : $"'{parts.Path.Replace("'", "'\"'\"'", StringComparison.Ordinal)}'";
        var rootArgument = $"\"{EscapeRoot(parts.WorktreeRoot)}\"";
        IReadOnlyList<string> git = plainPath ? new string[] { "git", "-C", rootArgument } : new string[] { "git", "-C", rootArgument, "--literal-pathspecs" };

        AddWords = plainPath ? [.. git, "add", pathArgument] : [.. git, "add", "--", pathArgument];
        CommitWords = [.. git, "commit", "-m", .. $"\"{parts.Message}\"".Split(' '), "--", pathArgument];
        Command = $"{string.Join(' ', AddWords)} && {string.Join(' ', CommitWords)}";
        Copy = new CopyButtonViewModel(new CopyButtonParts
        {
            Label = "Copy",
            Text = () => Command,
            Clipboard = parts.Clipboard,
            SpokenName = "Copy the git command"
        });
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