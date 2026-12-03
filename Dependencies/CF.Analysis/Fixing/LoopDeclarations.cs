using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Tells whether a name is already declared by a variable, a parameter or a local function where a for loop is: one the loop can
/// see, one declared further on in a block around the loop, which C# also counts, and one the loop declares in its code.
/// Nothing is asked of the compiler but what a name binds to at a position.
/// </summary>
internal static class LoopDeclarations
{
    /// <summary>Whether the name is declared where the loop is or inside it.</summary>
    /// <param name="model">What the compiler says of the text the loop is in.</param>
    /// <param name="loop">The loop.</param>
    /// <param name="name">The name.</param>
    public static bool IsDeclaredAround(SemanticModel model, ForStatementSyntax loop, string name)
    {
        return IsVisible(model, loop, name) || IsDeclaredInside(loop, name) || IsDeclaredInTheBlocksAround(loop, name);
    }

    // A local, a parameter, a range variable or a local function of that name that the loop can see.
    private static bool IsVisible(SemanticModel model, ForStatementSyntax loop, string name)
    {
        foreach(var symbol in model.LookupSymbols(loop.SpanStart, null, name, false))
        {
            if(IsOfTheCode(symbol))
                return true;
        }

        return false;
    }

    private static bool IsOfTheCode(ISymbol symbol)
    {
        if(symbol is IMethodSymbol method)
            return method.MethodKind == MethodKind.LocalFunction;

        return symbol.Kind == SymbolKind.Local || symbol.Kind == SymbolKind.Parameter || symbol.Kind == SymbolKind.RangeVariable;
    }

    private static bool IsDeclaredInside(ForStatementSyntax loop, string name)
    {
        foreach(var node in loop.DescendantNodes())
        {
            if(string.CompareOrdinal(NameDeclaredBy(node), name) == 0)
                return true;
        }

        return false;
    }

    // A variable declared later in a block around the loop has the whole block for its scope, the loop included.
    private static bool IsDeclaredInTheBlocksAround(ForStatementSyntax loop, string name)
    {
        foreach(var ancestor in loop.Ancestors())
        {
            if(ancestor is BlockSyntax block && IsDeclaredIn(block.Statements, name))
                return true;

            if(ancestor is SwitchStatementSyntax choice && IsDeclaredInASection(choice, name))
                return true;

            if(ancestor is CompilationUnitSyntax unit && IsDeclaredAmongStatements(unit, name))
                return true;
        }

        return false;
    }

    private static bool IsDeclaredInASection(SwitchStatementSyntax choice, string name)
    {
        foreach(var section in choice.Sections)
        {
            if(IsDeclaredIn(section.Statements, name))
                return true;
        }

        return false;
    }

    private static bool IsDeclaredAmongStatements(CompilationUnitSyntax unit, string name)
    {
        foreach(var member in unit.Members)
        {
            if(member is GlobalStatementSyntax global && IsDeclaredByStatement(global.Statement, name))
                return true;
        }

        return false;
    }

    private static bool IsDeclaredIn(SyntaxList<StatementSyntax> statements, string name)
    {
        foreach(var statement in statements)
        {
            if(IsDeclaredByStatement(statement, name))
                return true;
        }

        return false;
    }

    private static bool IsDeclaredByStatement(StatementSyntax statement, string name)
    {
        if(statement is LocalFunctionStatementSyntax function)
            return string.CompareOrdinal(function.Identifier.ValueText, name) == 0;

        if(!(statement is LocalDeclarationStatementSyntax declaration))
            return false;

        foreach(var variable in declaration.Declaration.Variables)
        {
            if(string.CompareOrdinal(variable.Identifier.ValueText, name) == 0)
                return true;
        }

        return false;
    }

    // The name a node declares for the code that follows it: a variable, a parameter, a pattern or out variable, a catch variable,
    // a loop variable, a local function, or a variable of a query; nothing for any other node.
    private static string NameDeclaredBy(SyntaxNode node)
    {
        if(node is VariableDeclaratorSyntax variable)
            return variable.Identifier.ValueText;

        if(node is ParameterSyntax parameter)
            return parameter.Identifier.ValueText;

        if(node is SingleVariableDesignationSyntax designation)
            return designation.Identifier.ValueText;

        if(node is CatchDeclarationSyntax catchVariable)
            return catchVariable.Identifier.ValueText;

        if(node is ForEachStatementSyntax each)
            return each.Identifier.ValueText;

        if(node is LocalFunctionStatementSyntax function)
            return function.Identifier.ValueText;

        return NameDeclaredByQuery(node);
    }

    private static string NameDeclaredByQuery(SyntaxNode node)
    {
        if(node is FromClauseSyntax from)
            return from.Identifier.ValueText;

        if(node is LetClauseSyntax let)
            return let.Identifier.ValueText;

        if(node is JoinClauseSyntax join)
            return join.Identifier.ValueText;

        if(node is JoinIntoClauseSyntax into)
            return into.Identifier.ValueText;

        if(node is QueryContinuationSyntax continuation)
            return continuation.Identifier.ValueText;

        return null;
    }
}