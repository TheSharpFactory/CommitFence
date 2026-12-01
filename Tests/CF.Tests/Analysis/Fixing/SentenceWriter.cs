using CF.Analysis.Catalog.Types;
using CF.Analysis.Fixing;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A writer written for a test: it writes the empty line as the writer of the product does and adds a sentence about it.
/// </summary>
internal sealed class SentenceWriter : FlagWriter
{
    private readonly BlankLineWriter _inner = new BlankLineWriter();

    public SentenceWriter()
        : base(StatementType.Name, StatementType.BlankLineBefore)
    {
    }

    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var written = _inner.WriteFlag(place, flag);

        return WriteResult.Written(written.Edits, written.AddedTokens, written.RemovedTokens, "adds an empty line, which the program does not notice");
    }
}