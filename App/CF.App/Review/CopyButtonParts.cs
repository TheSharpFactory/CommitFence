using System;

namespace CF.App.Review;

/// <summary>
/// What a copy button is made of: its words, the text it copies, the clipboard, whether it is the main button, and the name a
/// screen reader says.
/// </summary>
internal sealed class CopyButtonParts
{
    public string Label { get; init; }

    public Func<string> Text { get; init; }

    public Func<ITextClipboard> Clipboard { get; init; }

    public bool IsPrimary { get; init; }

    public string SpokenName { get; init; }
}