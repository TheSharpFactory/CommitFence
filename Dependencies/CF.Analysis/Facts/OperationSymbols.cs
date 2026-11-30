using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace CF.Analysis.Facts;

/// <summary>
/// The symbols the compiler resolved for one operation.
/// </summary>
/// <remarks>
/// They are the member it calls or reads, the operator or conversion method it uses, the type it was given, the type
/// that a pattern, a cast or typeof names. What an operation holds inside it is another operation, reached on its own.
/// </remarks>
internal static class OperationSymbols
{
    public static IEnumerable<ISymbol> Of(IOperation operation)
    {
        yield return operation.Type;
        foreach(var symbol in Resolved(operation))
        {
            yield return symbol;
        }
    }

    private static ISymbol[] Resolved(IOperation operation)
    {
        if(operation is IInvocationOperation invocation)
            return new ISymbol[] { invocation.TargetMethod };

        if(operation is IObjectCreationOperation creation)
            return new ISymbol[] { creation.Constructor };

        if(operation is IImplicitIndexerReferenceOperation implicitIndexer)
            return new ISymbol[] { implicitIndexer.IndexerSymbol, implicitIndexer.LengthSymbol };

        if(operation is IMemberReferenceOperation reference)
            return new ISymbol[] { reference.Member };

        if(operation is IBinaryOperation binary)
            return new ISymbol[] { binary.OperatorMethod };

        if(operation is IUnaryOperation unary)
            return new ISymbol[] { unary.OperatorMethod };

        if(operation is ICompoundAssignmentOperation compound)
            return new ISymbol[] { compound.OperatorMethod };

        if(operation is IIncrementOrDecrementOperation step)
            return new ISymbol[] { step.OperatorMethod };

        if(operation is IConversionOperation conversion)
            return new ISymbol[] { conversion.OperatorMethod };

        if(operation is IAnonymousFunctionOperation function)
            return new ISymbol[] { function.Symbol };

        if(operation is IVariableDeclaratorOperation declarator)
            return new ISymbol[] { declarator.Symbol };

        if(operation is ITypeOfOperation typeOf)
            return new ISymbol[] { typeOf.TypeOperand };

        if(operation is ISizeOfOperation sizeOf)
            return new ISymbol[] { sizeOf.TypeOperand };

        if(operation is IIsTypeOperation isType)
            return new ISymbol[] { isType.TypeOperand };

        if(operation is IDeclarationPatternOperation declaration)
            return new ISymbol[] { declaration.MatchedType };

        if(operation is ITypePatternOperation typePattern)
            return new ISymbol[] { typePattern.MatchedType };

        if(operation is IRecursivePatternOperation recursive)
            return new ISymbol[] { recursive.MatchedType };

        if(operation is ICatchClauseOperation clause)
            return new ISymbol[] { clause.ExceptionType };

        return Array.Empty<ISymbol>();
    }
}