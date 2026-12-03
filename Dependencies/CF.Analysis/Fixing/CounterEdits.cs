using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// The changes that rename a loop counter, with the tokens they take away and the tokens they put in.
/// </summary>
internal sealed class CounterEdits
{
    private readonly List<TextEdit> _edits = new List<TextEdit>();
    private readonly List<string> _removed = new List<string>();
    private readonly List<string> _added = new List<string>();

    /// <summary>Writes the name in place of the identifier, and notes the token that goes and the token that comes.</summary>
    /// <param name="identifier">The identifier of the counter, at its declaration or at a use.</param>
    /// <param name="name">The new name.</param>
    public void Rename(SyntaxToken identifier, string name)
    {
        _edits.Add(new TextEdit(identifier.SpanStart, identifier.Span.Length, name));
        _removed.Add(identifier.Text);
        _added.Add(name);
    }

    /// <summary>Writes the identifier again as it is, so that anything else that changes it waits for the next pass.</summary>
    /// <param name="identifier">The identifier.</param>
    public void Touch(SyntaxToken identifier)
    {
        _edits.Add(new TextEdit(identifier.SpanStart, identifier.Span.Length, identifier.Text));
    }

    /// <summary>What the writer answers: the changes and the tokens they change.</summary>
    public WriteResult ToResult()
    {
        return WriteResult.Written(_edits, _added, _removed, null);
    }
}