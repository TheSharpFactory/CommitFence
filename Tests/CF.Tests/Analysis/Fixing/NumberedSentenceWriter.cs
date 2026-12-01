using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it writes the empty line as the writer of the product does and adds a sentence that names the
/// line of the place, so that two places give two different sentences.
/// </summary>
internal sealed class NumberedSentenceWriter : FlagWriter
{
    private readonly BlankLineWriter _inner = new BlankLineWriter();

    public NumberedSentenceWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var written = _inner.WriteFlag(place, flag);
        var line = place.Node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

        return WriteResult.Written(written.Edits, written.AddedTokens, written.RemovedTokens, "adds an empty line before line " + line);
    }
}