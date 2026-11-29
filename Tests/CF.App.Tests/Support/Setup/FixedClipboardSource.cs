using CF.App.Review;

namespace CF.App.Tests.Support.Setup;

/// <summary>
/// Gives the one clipboard it holds to whoever asks for the clipboard.
/// </summary>
internal sealed class FixedClipboardSource
{
    private readonly ITextClipboard _clipboard;

    public FixedClipboardSource(ITextClipboard clipboard)
    {
        _clipboard = clipboard;
    }

    /// <summary>
    /// Gives the clipboard.
    /// </summary>
    /// <returns>The one clipboard this holds.</returns>
    public ITextClipboard Clipboard()
    {
        return _clipboard;
    }
}