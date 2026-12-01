using System.Collections.Generic;
using CF.Analysis.Reader;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes a creation written as <c>new()</c> as its plain form: <c>new Person()</c>. The type is the one the compiler gives the
/// creation, written with the shortest name that binds to that same type where the creation stands; the argument list and the
/// initializer stay as they are. The place is left alone when the type does not resolve in the file, when it cannot be written
/// in code and when its shortest name would mean another type there.
/// </summary>
internal sealed class TargetTypedNewForm : IPlainForm, INameRewriting, IOwnNameProof
{
    private static IReadOnlyList<string> NoTokens { get; } = new List<string>();

    /// <inheritdoc />
    public string Kind { get; } = ConstructKinds.TargetTypedNew;

    /// <inheritdoc />
    public WriteResult WriteWithout(Place place)
    {
        var creation = place.Node as ImplicitObjectCreationExpressionSyntax;
        var type = CreationType.Read(place);

        if(creation == null || !type.IsOpen)
            return WriteResult.Refused(type.Reason == null ? NameReasons.TypeCannotBeResolved() : type.Reason);

        var edits = new List<TextEdit>
        {
            new TextEdit(creation.NewKeyword.Span.End, 0, " " + type.Written)
        };

        return WriteResult.Written(edits, TokensOf(type.Written), NoTokens, null);
    }

    /// <inheritdoc />
    public string CheckName(ProofInput input, TakenPlace place)
    {
        return CreationProof.Check(input, place);
    }

    private static List<string> TokensOf(string written)
    {
        var tokens = new List<string>();

        foreach(var token in SyntaxFactory.ParseTypeName(written).DescendantTokens())
        {
            tokens.Add(token.Text);
        }

        return tokens;
    }
}