using CF.App.Review;

namespace CF.App.Parts;

/// <summary>The command a developer can copy after writing a file that belongs in the repository.</summary>
internal sealed class SetupNextStep
{
    public SetupNextStep(string path, string detail, string message, Func<ITextClipboard?> clipboard)
    {
        Lead = $"Commit {path} so the team gets it.";
        Detail = " " + detail;
        var add = path.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '/' or '_' or '-')
            && !path.StartsWith('-')
            ? $"git add {path}"
            : $"git --literal-pathspecs add -- '{path.Replace("'", "'\"'\"'", StringComparison.Ordinal)}'";
        Command = $"{add} && git commit -m \"{message}\"";
        Copy = new CopyButtonViewModel("Copy", () => Command, clipboard, spokenName: "Copy the git command");
    }

    public string Lead { get; }

    public string Detail { get; }

    public string Command { get; }

    public CopyButtonViewModel Copy { get; }
}
