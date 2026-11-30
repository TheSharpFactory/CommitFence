using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace CF.Analysis.Facts;

/// <summary>
/// Finds the uses that no name in the source stands for, because the compiler resolved them.
/// </summary>
/// <remarks>
/// They are found in the operation tree of every body, initializer and argument (indexers, operators, conversions,
/// target-typed new, initializers, extension methods, lambdas, inferred type arguments, patterns, the type of every
/// expression), and in what the syntax model alone tells (the methods that foreach, await and deconstruction call, the
/// constructor an attribute calls).
/// </remarks>
internal sealed class ResolvedUses
{
    private readonly SemanticModel _model;
    private readonly UseFactWriter _uses;
    private readonly CancellationToken _cancellation;
    private readonly HashSet<IOperation> _roots = new HashSet<IOperation>();

    public ResolvedUses(SemanticModel model, UseFactWriter uses, CancellationToken cancellation)
    {
        _model = model;
        _uses = uses;
        _cancellation = cancellation;
    }

    public void Add(SyntaxNode node)
    {
        AddOperations(node);
        if(node is AwaitExpressionSyntax awaitExpression)
        {
            AddAwait(awaitExpression);
        }
        else if(node is CommonForEachStatementSyntax loop)
        {
            AddForEach(loop);
        }
        else if(node is AssignmentExpressionSyntax assignment)
        {
            AddDeconstruction(_model.GetDeconstructionInfo(assignment), node);
        }
        else if(node is AttributeSyntax attribute)
        {
            _uses.AddSymbol(_model.GetSymbolInfo(attribute, _cancellation).Symbol, node, node.SpanStart);
        }
    }

    private void AddOperations(SyntaxNode node)
    {
        // a node that starts an operation tree has no parent operation; every other operation is reached from its root
        var operation = _model.GetOperation(node, _cancellation);

        if(operation == null || operation.Parent != null || !_roots.Add(operation))
            return;

        foreach(var inner in operation.DescendantsAndSelf())
        {
            AddOperation(inner);
        }
    }

    private void AddOperation(IOperation operation)
    {
        var syntax = operation.Syntax;

        if(syntax.SyntaxTree != _model.SyntaxTree || operation is IInstanceReferenceOperation)
            return;

        var position = UsePosition.Of(syntax);
        var called = CallDetails.Called(operation);

        foreach(var symbol in OperationSymbols.Of(operation))
        {
            // the method or constructor is called; the types it is made of, and the type of the expression, are only referred to
            var place = called != null && ReferenceEquals(symbol, called) ? CallDetails.Of(operation) : UsePlace.Reference;

            _uses.AddSymbol(symbol, syntax, position, place);
        }
    }

    private void AddAwait(AwaitExpressionSyntax node)
    {
        var info = _model.GetAwaitExpressionInfo(node);

        _uses.AddSymbol(info.GetAwaiterMethod, node, node.SpanStart);
        _uses.AddSymbol(info.IsCompletedProperty, node, node.SpanStart);
        _uses.AddSymbol(info.GetResultMethod, node, node.SpanStart);
    }

    private void AddForEach(CommonForEachStatementSyntax node)
    {
        var info = _model.GetForEachStatementInfo(node);
        var position = node.ForEachKeyword.SpanStart;

        _uses.AddSymbol(info.GetEnumeratorMethod, node, position);
        _uses.AddSymbol(info.MoveNextMethod, node, position);
        _uses.AddSymbol(info.CurrentProperty, node, position);
        _uses.AddSymbol(info.DisposeMethod, node, position);
        _uses.AddSymbol(info.ElementType, node, position);
        _uses.AddSymbol(info.ElementConversion.MethodSymbol, node, position);
        if(node is ForEachVariableStatementSyntax variables)
            AddDeconstruction(_model.GetDeconstructionInfo(variables), node);
    }

    private void AddDeconstruction(DeconstructionInfo info, SyntaxNode node)
    {
        _uses.AddSymbol(info.Method, node, node.SpanStart);
        if(info.Conversion.HasValue)
            _uses.AddSymbol(info.Conversion.Value.MethodSymbol, node, node.SpanStart);

        foreach(var nested in info.Nested)
        {
            AddDeconstruction(nested, node);
        }
    }
}