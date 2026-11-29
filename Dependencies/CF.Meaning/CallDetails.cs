using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace CF.Meaning;

/// <summary>
/// What an invocation or an object creation says about the call: the type arguments it was made with and the parameter
/// types of the arguments the code wrote.
/// </summary>
internal static class CallDetails
{
    private static string Separator { get; } = ", ";

    /// <summary>
    /// What an operation calls: the method of an invocation, the constructor of an object creation (the created type when
    /// it has no constructor of its own, as a struct made with no arguments), or nothing when it is neither.
    /// </summary>
    public static ISymbol Called(IOperation operation)
    {
        switch(operation)
        {
            case IInvocationOperation invocation:
                return invocation.TargetMethod;
            case IObjectCreationOperation creation:
                return creation.Constructor != null ? creation.Constructor : creation.Type;
            default:
                return null;
        }
    }

    /// <summary>The details of the call the operation makes; call only for an operation that has something it calls.</summary>
    public static UsePlace Of(IOperation operation)
    {
        switch(operation)
        {
            case IInvocationOperation invocation:
                return UsePlace.Call(TypesText(invocation.TargetMethod.TypeArguments), PassedTypes(invocation.Arguments, IsReduced(invocation)));
            case IObjectCreationOperation creation:
                return UsePlace.Call(CreatedTypeArguments(creation), PassedTypes(creation.Arguments, false));
            default:
                return UsePlace.Reference;
        }
    }

    private static string CreatedTypeArguments(IObjectCreationOperation creation)
    {
        if(creation.Type is INamedTypeSymbol created)
            return TypesText(created.TypeArguments);

        return string.Empty;
    }

    private static string TypesText(ImmutableArray<ITypeSymbol> types)
    {
        var names = new List<string>();

        foreach(var type in types)
        {
            names.Add(SymbolText.TypeText(type));
        }

        return string.Join(Separator, names);
    }

    /// <summary>
    /// The parameter types that receive an argument the code wrote, in parameter order whatever the order the arguments
    /// were written in. A params parameter counts when an array was written for it or values were written to be made into
    /// one, not when the compiler made an empty array. An argument that is the constant null does not count, a parameter
    /// left to its default does not, and neither does the receiver of an extension method called on it.
    /// </summary>
    private static string PassedTypes(ImmutableArray<IArgumentOperation> arguments, bool reduced)
    {
        var byParameter = new SortedDictionary<int, string>();

        foreach(var argument in arguments)
        {
            if(argument.Parameter == null || !IsWritten(argument) || IsNull(argument.Value) || IsReceiver(argument, reduced))
                continue;

            byParameter[argument.Parameter.Ordinal] = SymbolText.TypeText(argument.Parameter.Type);
        }

        var names = new List<string>(byParameter.Values);

        return string.Join(Separator, names);
    }

    /// <summary>Whether an invocation calls an extension method on the value it is called on, not as a static method.</summary>
    private static bool IsReduced(IInvocationOperation invocation)
    {
        return invocation.TargetMethod.IsExtensionMethod && invocation.Instance == null && invocation.Syntax is InvocationExpressionSyntax written && written.Expression is MemberAccessExpressionSyntax;
    }

    private static bool IsReceiver(IArgumentOperation argument, bool reduced)
    {
        return reduced && argument.Parameter != null && argument.Parameter.Ordinal == 0 && argument.Syntax is not ArgumentSyntax;
    }

    private static bool IsWritten(IArgumentOperation argument)
    {
        if(argument.ArgumentKind == ArgumentKind.Explicit)
            return true;

        return argument.ArgumentKind == ArgumentKind.ParamArray && argument.Value is IArrayCreationOperation array && HasValues(array);
    }

    private static bool HasValues(IArrayCreationOperation array)
    {
        return array.Initializer != null && array.Initializer.ElementValues.Length > 0;
    }

    private static bool IsNull(IOperation value)
    {
        return value.ConstantValue.HasValue && value.ConstantValue.Value == null;
    }
}