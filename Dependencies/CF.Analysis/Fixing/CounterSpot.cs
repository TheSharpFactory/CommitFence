using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// What is written at the place of a loop counter: the for loop, the variable it declares first and every place that uses it,
/// or the reason the counter cannot be renamed.
/// </summary>
internal sealed class CounterSpot
{
    private CounterSpot(ForStatementSyntax loop, ILocalSymbol counter, IReadOnlyList<IdentifierNameSyntax> uses)
    {
        Loop = loop;
        Counter = counter;
        Uses = uses;
    }

    private CounterSpot(string reason)
    {
        Reason = reason;
    }

    /// <summary>The for loop; nothing when there is a reason.</summary>
    public ForStatementSyntax Loop { get; }

    /// <summary>The first variable the loop declares; nothing when there is a reason.</summary>
    public ILocalSymbol Counter { get; }

    /// <summary>Every name in the loop that binds to the counter; nothing when there is a reason.</summary>
    public IReadOnlyList<IdentifierNameSyntax> Uses { get; }

    /// <summary>Why the counter is left alone, in plain words; nothing when it can be renamed.</summary>
    public string Reason { get; }

    /// <summary>Whether the counter can be renamed.</summary>
    public bool IsOpen
    {
        get
        {
            return Reason == null;
        }
    }

    /// <summary>The first variable a for loop declares; nothing when it declares none.</summary>
    /// <param name="loop">The loop.</param>
    public static VariableDeclaratorSyntax DeclaratorOf(ForStatementSyntax loop)
    {
        if(loop == null || loop.Declaration == null || loop.Declaration.Variables.Count == 0)
            return null;

        return loop.Declaration.Variables[0];
    }

    /// <summary>Reads the counter of the loop at the place.</summary>
    /// <param name="place">The place of a loop.</param>
    public static CounterSpot Read(Place place)
    {
        var loop = place.Node as ForStatementSyntax;
        var model = place.Model;
        var declarator = DeclaratorOf(loop);

        if(model == null || declarator == null)
            return new CounterSpot(NameReasons.NotAForCounter());

        var counter = model.GetDeclaredSymbol(declarator) as ILocalSymbol;

        if(counter == null)
            return new CounterSpot(NameReasons.NotAForCounter());

        var uses = new List<IdentifierNameSyntax>();
        var reason = FindUses(model, loop, counter, uses);

        if(reason == null)
            reason = CounterUses.Reason(model, loop, uses);

        if(reason != null)
            return new CounterSpot(reason);

        return new CounterSpot(loop, counter, uses);
    }

    // Collects the names bound to the counter; a name spelled like it that binds to nothing might be one more use.
    private static string FindUses(SemanticModel model, ForStatementSyntax loop, ILocalSymbol counter, List<IdentifierNameSyntax> uses)
    {
        foreach(var node in loop.DescendantNodes())
        {
            if(!(node is IdentifierNameSyntax name))
                continue;

            var symbol = model.GetSymbolInfo(name).Symbol;

            if(SymbolEqualityComparer.Default.Equals(symbol, counter))
            {
                uses.Add(name);

                continue;
            }

            if(symbol == null && CounterNames.IsPlainName(name) && string.CompareOrdinal(name.Identifier.ValueText, counter.Name) == 0)
                return NameReasons.CounterUseDoesNotResolve();
        }

        return null;
    }
}