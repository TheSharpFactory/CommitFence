using CF.CodeGeneration;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// One type of declaration the fix writes through the artifact model: which syntax node it is made from, how the node is read
/// into an object of the model, which writer of the model writes the object, and where the head of the declaration ends.
/// </summary>
internal abstract class DeclarationType
{
    protected DeclarationType(string artifactType, ArtifactKind kind, string noun, string tailText)
    {
        ArtifactType = artifactType;
        Kind = kind;
        Noun = noun;
        TailText = tailText;
    }

    /// <summary>The artifact type of the catalog the declaration is.</summary>
    public string ArtifactType { get; }

    /// <summary>The kind of object of the model the declaration is read into.</summary>
    public ArtifactKind Kind { get; }

    /// <summary>The word that names the declaration in a sentence: class, method, constructor, field or property.</summary>
    public string Noun { get; }

    /// <summary>The token the writer of the model adds after the head, which is not part of the head; nothing when it adds none.</summary>
    public string TailText { get; }

    /// <summary>Whether the node is exactly the kind of syntax this type is made from.</summary>
    /// <param name="node">The syntax node of the place.</param>
    public abstract bool Accepts(SyntaxNode node);

    /// <summary>Reads the head of the declaration into an object of the model; the node is one this type accepts.</summary>
    /// <param name="node">The syntax node of the place.</param>
    public abstract DeclarationRead Read(SyntaxNode node);

    /// <summary>The last token of the head: the token before the body, or the last token of a declaration that has none.</summary>
    /// <param name="node">The syntax node of the place.</param>
    public abstract SyntaxToken LastHeadToken(SyntaxNode node);

    /// <summary>
    /// The documentation comment the writers of the model write for the declaration, with an empty summary, in the pieces it is
    /// completed by. The object is the one the declaration was read into; it is given the summary and the names the reader uses.
    /// </summary>
    /// <param name="node">The syntax node of the place.</param>
    /// <param name="model">The declaration, as an object this type reads.</param>
    public abstract CommentParts Comment(SyntaxNode node, DeclarationBase model);

    /// <summary>Why a documentation comment cannot be written for the declaration, in plain words; nothing when it can.</summary>
    /// <param name="node">The syntax node of the place.</param>
    public virtual string CommentReason(SyntaxNode node)
    {
        return null;
    }

    /// <summary>The text the writer of the model writes for the object.</summary>
    /// <param name="model">The declaration, as an object this type reads.</param>
    public abstract string Write(DeclarationBase model);
}