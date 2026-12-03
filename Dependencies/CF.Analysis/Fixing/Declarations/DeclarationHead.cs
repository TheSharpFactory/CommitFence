using System.Collections.Generic;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The head of one declaration, read into the model and proven: the tokens the code has, and the tokens the writer of the model
/// writes when it writes the object back unchanged, which are the same. Or the reason the declaration is left alone.
/// </summary>
internal sealed class DeclarationHead
{
    private DeclarationHead(DeclarationType type, SyntaxNode node)
    {
        Type = type;
        Node = node;
    }

    /// <summary>The type of the declaration.</summary>
    public DeclarationType Type { get; }

    /// <summary>The syntax node of the declaration.</summary>
    public SyntaxNode Node { get; }

    /// <summary>Why the declaration is left alone, in plain words; nothing when it can be written through the model.</summary>
    public string Reason { get; private init; }

    /// <summary>The declaration as an object of the model.</summary>
    public DeclarationBase Model { get; private init; }

    /// <summary>The tokens of the head in the file, each with its place.</summary>
    public IReadOnlyList<HeadToken> Found { get; private init; }

    /// <summary>The tokens the writer of the model writes for the object, which are the tokens of the head.</summary>
    public IReadOnlyList<HeadToken> Written { get; private init; }

    /// <summary>Whether the writer of the model, writing the object unchanged, wrote the token it adds after the head.</summary>
    public bool WritesTail { get; private init; }

    /// <summary>How the file is laid out.</summary>
    public FileLayout Layout { get; private init; }

    /// <summary>True when the declaration can be written through the model.</summary>
    public bool IsOpen
    {
        get
        {
            return Reason == null;
        }
    }

    /// <summary>Reads the head of the declaration into the model and writes it back, unchanged, to prove the two are the same.</summary>
    /// <param name="type">The type of the declaration.</param>
    /// <param name="node">The syntax node of the place.</param>
    public static DeclarationHead Open(DeclarationType type, SyntaxNode node)
    {
        if(!type.Accepts(node))
            return Refused(type, node, DeclarationReasons.ThisKindCannotBeFixed());

        if(node.Parent is InterfaceDeclarationSyntax)
            return Refused(type, node, DeclarationReasons.MemberOfInterface());

        var read = type.Read(node);

        if(read.Reason != null)
            return Refused(type, node, read.Reason);

        return Prove(type, node, read.Model);
    }

    private static DeclarationHead Refused(DeclarationType type, SyntaxNode node, string reason)
    {
        return new DeclarationHead(type, node) { Reason = reason };
    }

    // The tokens of the head in the file and the tokens the model writes for the object are lexed the same way and compared.
    private static DeclarationHead Prove(DeclarationType type, SyntaxNode node, DeclarationBase model)
    {
        var source = node.SyntaxTree.GetText();
        var start = node.GetFirstToken().SpanStart;
        var end = type.LastHeadToken(node).Span.End;
        var found = HeadTokens.Lex(source.ToString(TextSpan.FromBounds(start, end)), start);
        var written = HeadTokens.OfModel(type, model, out var writesTail);

        return new DeclarationHead(type, node)
        {
            Model = model,
            Found = found,
            Written = written,
            WritesTail = writesTail,
            Layout = new FileLayout(node.SyntaxTree),
            Reason = HeadGuard.Check(found, written, source)
        };
    }
}