using System.Collections.Generic;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// What makes two names the same symbol: the same kind and the same documentation id, so never a local or a parameter.
/// </summary>
public sealed class SymbolIdentityTests
{
    private static List<ISymbol> SymbolsNamed(string text, string name)
    {
        var walk = FixWalker.Walk(text, SourceCodeKind.Regular, new FixInput { Text = text });
        var symbols = new List<ISymbol>();

        foreach(var node in walk.Tree.GetRoot().DescendantNodes())
        {
            if(node is IdentifierNameSyntax identifier && string.CompareOrdinal(identifier.Identifier.Text, name) == 0)
                symbols.Add(SymbolIdentity.BoundTo(walk.Model, identifier));
        }

        return symbols;
    }

    /// <summary>
    /// A field named twice is the same symbol, and another field is not.
    /// </summary>
    [Fact]
    public void AFieldNamedTwiceIsTheSameSymbolAndAnotherFieldIsNot()
    {
        var text = Lines("class A", "{", "    int f;", "    int g;", "    void M()", "    {", "        f = 1;", "        f = 2;", "        g = 3;", "    }", "}");
        var fields = SymbolsNamed(text, "f");
        var other = SymbolsNamed(text, "g");

        Assert.True(SymbolIdentity.AreSame(fields[0], fields[1]));
        Assert.False(SymbolIdentity.AreSame(fields[0], other[0]));
    }

    /// <summary>
    /// A local and a parameter, named twice, are never the same symbol: the compiler gives them no documentation id.
    /// </summary>
    [Fact]
    public void ALocalAndAParameterAreNeverTheSameSymbol()
    {
        var text = Lines("class A", "{", "    void M(int p)", "    {", "        var a = 1;", "        a = p;", "        a = p;", "    }", "}");
        var locals = SymbolsNamed(text, "a");
        var parameters = SymbolsNamed(text, "p");

        Assert.False(SymbolIdentity.AreSame(locals[0], locals[1]));
        Assert.False(SymbolIdentity.AreSame(parameters[0], parameters[1]));
    }

    /// <summary>
    /// A name that does not resolve has no symbol, so it is never the same as anything.
    /// </summary>
    [Fact]
    public void ANameThatDoesNotResolveIsNeverTheSameSymbol()
    {
        var text = Lines("class A", "{", "    int f;", "    void M()", "    {", "        f = Missing;", "    }", "}");
        var missing = SymbolsNamed(text, "Missing");
        var field = SymbolsNamed(text, "f");

        Assert.Null(missing[0]);
        Assert.False(SymbolIdentity.AreSame(missing[0], field[0]));
        Assert.False(SymbolIdentity.AreSame(field[0], missing[0]));
    }

    /// <summary>
    /// A local or a parameter is the same symbol when it is declared at the same place of the text once the changes made to the
    /// text are followed, and is not the same when the place it is declared at is not where the other one is.
    /// </summary>
    [Fact]
    public void ALocalAndAParameterAreTheSameWhenDeclaredAtTheSamePlaceOnceTheTextMoved()
    {
        var text = Lines("class A", "{", "    void M(int p)", "    {", "        var a = 1;", "        a = p;", "    }", "}");
        var moved = text.Insert(20, "ore");
        var trail = new PositionTrail();

        trail.Add(new PositionMap(new List<TextEdit> { new TextEdit(20, 0, "ore") }));

        var before = SymbolsNamed(text, "a");
        var parameterBefore = SymbolsNamed(text, "p");
        var after = SymbolsNamed(moved, "a");
        var parameterAfter = SymbolsNamed(moved, "p");

        Assert.True(SymbolIdentity.AreSameAt(before[0], after[0], trail));
        Assert.True(SymbolIdentity.AreSameAt(parameterBefore[0], parameterAfter[0], trail));
        Assert.False(SymbolIdentity.AreSameAt(before[0], parameterAfter[0], trail));
        Assert.False(SymbolIdentity.AreSameAt(before[0], after[0], new PositionTrail()));
    }
}