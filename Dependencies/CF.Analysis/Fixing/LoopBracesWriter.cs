using CF.Analysis.Catalog.Types;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes the braces of the body of a for, foreach, while or do loop.
/// </summary>
internal sealed class LoopBracesWriter : BracesWriter
{
    public LoopBracesWriter()
        : base(LoopType.Loop)
    {
    }

    /// <inheritdoc />
    public override BracedBody BodyOf(SyntaxNode node)
    {
        return BracedBody.OfLoop(node);
    }
}