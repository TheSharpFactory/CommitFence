using System.Collections.Generic;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Reads the tokens of a text with the lexer alone: the head of a declaration in a file, and the text the model writes for
/// a declaration. Both go through the same lexer, so two texts that hold the same code give the same tokens.
/// </summary>
internal static class HeadTokens
{
    private static readonly CSharpParseOptions _options = ProjectAnalysis.ParseOptionsOf(CodeAnalyzer.Symbols);

    /// <summary>The tokens of a text, without the token that marks its end.</summary>
    /// <param name="text">The text.</param>
    /// <param name="offset">Where the text starts in the file it was cut from; 0 for a text that is not in a file.</param>
    public static List<HeadToken> Lex(string text, int offset)
    {
        var tokens = new List<HeadToken>();

        foreach(var token in SyntaxFactory.ParseTokens(text, 0, 0, _options))
        {
            if(!token.IsKind(SyntaxKind.EndOfFileToken))
                tokens.Add(new HeadToken(token, offset));
        }

        return tokens;
    }

    /// <summary>
    /// The tokens of the head of the declaration, as the model writes it: the text of the writer less the token it adds after
    /// the head, when the type of the declaration has one.
    /// </summary>
    /// <param name="type">The type of the declaration.</param>
    /// <param name="model">The declaration, as an object of the model.</param>
    public static List<HeadToken> OfModel(DeclarationType type, DeclarationBase model)
    {
        return OfModel(type, model, out _);
    }

    /// <summary>
    /// The tokens of the head of the declaration, as the model writes it, and whether the writer wrote the token it adds after
    /// the head: it does not for every object, as a method that has no body is written with a semicolon and one that has none is not.
    /// </summary>
    /// <param name="type">The type of the declaration.</param>
    /// <param name="model">The declaration, as an object of the model.</param>
    /// <param name="writesTail">Whether the text of the writer ended with the token the type adds after the head.</param>
    public static List<HeadToken> OfModel(DeclarationType type, DeclarationBase model, out bool writesTail)
    {
        var tokens = Lex(type.Write(model), 0);

        writesTail = type.TailText != null && tokens.Count > 0 && string.CompareOrdinal(tokens[tokens.Count - 1].Text, type.TailText) == 0;

        if(writesTail)
            tokens.RemoveAt(tokens.Count - 1);

        return tokens;
    }
}