using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog;
using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

/// <summary>Reads the layout of a statement and what it follows.</summary>
internal sealed class StatementProperties
{
    private readonly StatementSyntax _statement;
    private readonly SyntaxNodeOrToken _previous;
    private readonly bool _openingDeclarations;

    /// <summary>Creates a reader for one statement in its block or switch section.</summary>
    /// <param name="statement">The statement to describe.</param>
    /// <param name="previous">The preceding statement or the brace or label before the first statement.</param>
    /// <param name="openingDeclarations">Whether all statements so far are local declarations.</param>
    public StatementProperties(StatementSyntax statement, SyntaxNodeOrToken previous, bool openingDeclarations)
    {
        _statement = statement;
        _previous = previous;
        _openingDeclarations = openingDeclarations;
    }

    /// <summary>Reads all statement properties.</summary>
    /// <param name="own">The statement's span.</param>
    /// <param name="gap">The layout span from the preceding statement, brace or label.</param>
    /// <param name="firstAssert">Whether this is the first assertion after other statements in a test method.</param>
    /// <returns>The syntax properties for this statement.</returns>
    public IReadOnlyList<Property> Create(SourceSpan own, SourceSpan gap, bool firstAssert)
    {
        return new PropertyList()
            .Syntax(StatementType.Kind, KindOf(_statement.Kind()))
            .Syntax(StatementType.BlankLineBefore, HasBlankLineBefore(gap))
            .Syntax(StatementType.Follows, Follows())
            .Syntax(StatementType.GuardsPrevious, GuardsPrevious())
            .Syntax(StatementType.FirstAssert, firstAssert)
            .Syntax(CSharpNames.Lines, own.EndLine - own.StartLine + 1)
            .ToList();
    }

    /// <summary>Looks for an xUnit test attribute by its written name.</summary>
    /// <param name="method">The method whose attributes are checked.</param>
    /// <returns>Whether the method has a Fact or Theory attribute.</returns>
    public static bool IsTestMethod(MethodDeclarationSyntax method)
    {
        foreach(var list in method.AttributeLists)
        {
            foreach(var attribute in list.Attributes)
            {
                if(IsTestAttribute(attribute.Name.GetLastToken().ValueText.AsSpan()))
                    return true;
            }
        }

        return false;
    }

    /// <summary>Looks inside the statement for an invocation on the written name Assert.</summary>
    /// <param name="statement">A statement from the test method's body.</param>
    /// <returns>Whether an Assert call appears outside nested functions.</returns>
    public static bool ContainsAssert(StatementSyntax statement)
    {
        foreach(var node in statement.DescendantNodes(DescendIntoStatement))
        {
            if(node is InvocationExpressionSyntax call && IsAssertCall(call))
                return true;
        }

        return false;
    }

    private static bool IsTestAttribute(ReadOnlySpan<char> name)
    {
        return name.SequenceEqual("Fact") || name.SequenceEqual("FactAttribute")
            || name.SequenceEqual("Theory") || name.SequenceEqual("TheoryAttribute");
    }

    private static bool IsAssertCall(InvocationExpressionSyntax call)
    {
        if(!(call.Expression is MemberAccessExpressionSyntax member))
            return false;

        return member.IsKind(SyntaxKind.SimpleMemberAccessExpression) && member.Expression is IdentifierNameSyntax name
            && string.CompareOrdinal(name.Identifier.ValueText, "Assert") == 0;
    }

    private static bool DescendIntoStatement(SyntaxNode node)
    {
        return !(node is AnonymousFunctionExpressionSyntax) && !(node is LocalFunctionStatementSyntax);
    }

    private bool HasBlankLineBefore(SourceSpan gap)
    {
        if(gap.EndLine - gap.StartLine < 2)
            return false;

        var first = _statement.GetFirstToken();
        var lines = _statement.SyntaxTree.GetText().Lines;
        var whitespaceStart = first.FullSpan.Start;

        foreach(var trivia in first.LeadingTrivia)
        {
            if(trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                var line = lines.GetLineFromPosition(trivia.SpanStart);
                var lineNumber = line.LineNumber + 1;

                if((lineNumber > gap.StartLine) && (lineNumber < gap.EndLine) && (whitespaceStart <= line.Start))
                    return true;
            }

            if(!trivia.IsKind(SyntaxKind.WhitespaceTrivia))
                whitespaceStart = trivia.Span.End;
        }

        return false;
    }

    private string Follows()
    {
        if(_previous.IsToken)
            return "none";

        if(_previous.IsKind(SyntaxKind.LocalDeclarationStatement))
            return _openingDeclarations ? "opening-declaration" : "declaration";

        if(_previous.AsNode() is IfStatementSyntax previousIf && IsEarlyExit(previousIf))
            return "early-exit";

        return "other";
    }

    private static bool IsEarlyExit(IfStatementSyntax statement)
    {
        if(statement.Else != null)
            return false;

        var body = statement.Statement;

        if(body is BlockSyntax block)
        {
            if(block.Statements.Count != 1)
                return false;

            body = block.Statements[0];
        }

        switch(body.Kind())
        {
            case SyntaxKind.ReturnStatement:
            case SyntaxKind.ContinueStatement:
            case SyntaxKind.BreakStatement:
            case SyntaxKind.ThrowStatement:
                return true;
            default:
                return false;
        }
    }

    private bool GuardsPrevious()
    {
        if(!(_statement is IfStatementSyntax guard))
            return false;

        var declarations = DeclarationScope(_previous.AsNode());

        if(declarations == null)
            return false;

        var names = DeclaredNames(declarations);

        if(names.Count == 0)
            return false;

        foreach(var node in guard.Condition.DescendantNodesAndSelf())
        {
            if(node is IdentifierNameSyntax name && IsRead(name) && names.Contains(name.Identifier.ValueText))
                return true;
        }

        return false;
    }

    private static SyntaxNode DeclarationScope(SyntaxNode previous)
    {
        if(previous is LocalDeclarationStatementSyntax local)
            return local.Declaration;

        if(previous is ExpressionStatementSyntax expression)
            return expression.Expression;

        if(previous is IfStatementSyntax previousIf)
            return previousIf.Condition;

        return null;
    }

    private static HashSet<string> DeclaredNames(SyntaxNode declarations)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach(var node in declarations.DescendantNodesAndSelf(DescendIntoStatement))
        {
            if(node is VariableDeclaratorSyntax variable)
                names.Add(variable.Identifier.ValueText);
            if(node is SingleVariableDesignationSyntax designation && IsDeclarationExpression(designation))
                names.Add(designation.Identifier.ValueText);
        }

        return names;
    }

    private static bool IsDeclarationExpression(SingleVariableDesignationSyntax designation)
    {
        var parent = designation.Parent;

        while(parent is ParenthesizedVariableDesignationSyntax)
        {
            parent = parent.Parent;
        }

        return parent is DeclarationExpressionSyntax;
    }

    private static bool IsRead(IdentifierNameSyntax name)
    {
        var parent = name.Parent;

        if(parent is MemberAccessExpressionSyntax access && access.Name == name)
            return false;

        if(parent is MemberBindingExpressionSyntax || parent is NameColonSyntax || parent is NameEqualsSyntax)
            return false;

        if(parent is AssignmentExpressionSyntax assignment && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) && assignment.Left == name)
            return false;

        return !(parent is ArgumentSyntax argument) || !argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword);
    }

    private static string KindOf(SyntaxKind kind)
    {
        switch(kind)
        {
            case SyntaxKind.LocalDeclarationStatement:
                return "declaration";
            case SyntaxKind.ExpressionStatement:
                return "expression";
            case SyntaxKind.IfStatement:
                return "if";
            case SyntaxKind.ReturnStatement:
                return "return";
            case SyntaxKind.ThrowStatement:
                return "throw";
            case SyntaxKind.BreakStatement:
                return "break";
            case SyntaxKind.ContinueStatement:
                return "continue";
            case SyntaxKind.ForStatement:
                return "for";
            case SyntaxKind.ForEachStatement:
            case SyntaxKind.ForEachVariableStatement:
                return "foreach";
            case SyntaxKind.WhileStatement:
                return "while";
            case SyntaxKind.DoStatement:
                return "do";
            case SyntaxKind.SwitchStatement:
                return "switch";
            case SyntaxKind.TryStatement:
                return "try";
            case SyntaxKind.UsingStatement:
                return "using";
            case SyntaxKind.LockStatement:
                return "lock";
            case SyntaxKind.Block:
                return "block";
            case SyntaxKind.YieldReturnStatement:
            case SyntaxKind.YieldBreakStatement:
                return "yield";
            case SyntaxKind.GotoStatement:
            case SyntaxKind.GotoCaseStatement:
            case SyntaxKind.GotoDefaultStatement:
                return "goto";
            case SyntaxKind.LocalFunctionStatement:
                return "local-function";
            case SyntaxKind.EmptyStatement:
                return "empty";
            case SyntaxKind.CheckedStatement:
            case SyntaxKind.UncheckedStatement:
                return "checked";
            case SyntaxKind.FixedStatement:
                return "fixed";
            case SyntaxKind.UnsafeStatement:
                return "unsafe";
            case SyntaxKind.LabeledStatement:
                return "labeled";
            default:
                return "other";
        }
    }
}