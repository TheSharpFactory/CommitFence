using CF.Core.Code;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// A place a fix looks at: the artifact, the text it is in, and its syntax node.
/// </summary>
internal sealed class Place
{
    public Place(Artifact artifact, string text, SyntaxNode node)
    {
        Artifact = artifact;
        Text = text;
        Node = node;
    }

    /// <summary>The artifact, as the review read it.</summary>
    public Artifact Artifact { get; }

    /// <summary>The text of the file the artifact is in.</summary>
    public string Text { get; }

    /// <summary>The syntax node of the artifact; nothing when a caller has no code to show.</summary>
    public SyntaxNode Node { get; }

    /// <summary>What the compiler says of the text, asked only what a name binds to; nothing when a caller has no code to show.</summary>
    public SemanticModel Model { get; init; }
}