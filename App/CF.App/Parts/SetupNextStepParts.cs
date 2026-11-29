using System;
using CF.App.Review;

namespace CF.App.Parts;

/// <summary>
/// What the next step of a setup is made of: the root of the worktree, the path, the detail, the message, and the clipboard.
/// </summary>
internal sealed class SetupNextStepParts
{
    public string WorktreeRoot { get; init; }

    public string Path { get; init; }

    public string Detail { get; init; }

    public string Message { get; init; }

    public Func<ITextClipboard> Clipboard { get; init; }
}