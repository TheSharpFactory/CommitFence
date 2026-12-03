using CF.Analysis.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// The writer of the braces of a body, for an artifact type whose statement has a body: it wraps the body in braces, or takes
/// the braces off a body of one statement.
/// </summary>
internal abstract class BracesWriter : FlagWriter
{
    protected BracesWriter(string artifactType)
        : base(artifactType, CSharpNames.Braces)
    {
    }

    /// <summary>The body of the statement of the place; nothing when the node is not a statement of this type.</summary>
    /// <param name="node">The syntax node of the place.</param>
    public abstract BracedBody BodyOf(SyntaxNode node);

    /// <inheritdoc />
    public override WriteResult WriteFlag(Place place, bool flag)
    {
        var body = BodyOf(place.Node);

        if(body == null)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        if(flag == (body.Body is BlockSyntax))
            return WriteResult.Refused(WriterReasons.AlreadyHasTheValue());

        if(flag)
            return new BraceAdding(place, body).Write();

        return new BraceRemoving(place, body).Write();
    }
}