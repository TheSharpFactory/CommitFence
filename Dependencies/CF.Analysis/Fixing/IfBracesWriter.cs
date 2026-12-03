using CF.Analysis.Catalog;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes the braces of the body of an if statement.
/// </summary>
internal sealed class IfBracesWriter : BracesWriter
{
    public IfBracesWriter()
        : base(CSharpNames.IfStatement)
    {
    }

    /// <inheritdoc />
    public override BracedBody BodyOf(SyntaxNode node)
    {
        return BracedBody.OfIf(node);
    }
}