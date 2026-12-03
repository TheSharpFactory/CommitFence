using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// What a writer answers when asked to write: the changes to the text with the tokens it adds and removes, or the
/// reason it did not.
/// </summary>
internal sealed class WriteResult
{
    private WriteResult(IReadOnlyList<TextEdit> edits, IReadOnlyList<string> added, IReadOnlyList<string> removed, string effect)
    {
        Edits = edits;
        AddedTokens = added;
        RemovedTokens = removed;
        Effect = effect;
    }

    private WriteResult(string reason)
    {
        Edits = new List<TextEdit>();
        AddedTokens = new List<string>();
        RemovedTokens = new List<string>();
        Reason = reason;
    }

    /// <summary>True when the writer made its changes; false when it gives a reason.</summary>
    public bool IsWritten
    {
        get
        {
            return Reason == null;
        }
    }

    /// <summary>The changes to the text; empty when there is a reason.</summary>
    public IReadOnlyList<TextEdit> Edits { get; }

    /// <summary>The tokens the writer declares it adds, each a text.</summary>
    public IReadOnlyList<string> AddedTokens { get; }

    /// <summary>The tokens the writer declares it removes, each a text.</summary>
    public IReadOnlyList<string> RemovedTokens { get; }

    /// <summary>
    /// The lines of comment the writer declares it adds, each the text of a line without its indentation and its line ending;
    /// empty for a writer that adds none.
    /// </summary>
    public IReadOnlyList<string> AddedCommentLines { get; private init; } = new List<string>();

    /// <summary>A sentence that says what the change does to the program; nothing when it does nothing to it.</summary>
    public string Effect { get; }

    /// <summary>The reason nothing was written, in plain words; nothing when the changes were made.</summary>
    public string Reason { get; }

    /// <summary>The writer made these changes.</summary>
    public static WriteResult Written(IReadOnlyList<TextEdit> edits, IReadOnlyList<string> added, IReadOnlyList<string> removed, string effect)
    {
        return new WriteResult(edits, added, removed, effect);
    }

    /// <summary>The writer added lines of comment and no token: it declares the lines.</summary>
    /// <param name="edits">The changes to the text.</param>
    /// <param name="commentLines">The lines of comment the changes add, each without its indentation and its line ending.</param>
    /// <param name="effect">A sentence that says what the change does; nothing when it says none.</param>
    public static WriteResult WrittenComment(IReadOnlyList<TextEdit> edits, IReadOnlyList<string> commentLines, string effect)
    {
        return new WriteResult(edits, new List<string>(), new List<string>(), effect)
        {
            AddedCommentLines = commentLines
        };
    }

    /// <summary>The writer did not write, for this reason.</summary>
    public static WriteResult Refused(string reason)
    {
        return new WriteResult(reason);
    }
}