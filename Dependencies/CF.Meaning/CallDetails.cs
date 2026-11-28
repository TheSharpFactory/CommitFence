using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace CF.Meaning;

/// <summary>
/// What an invocation or an object creation says about the call: the type arguments it was made with and the parameter
/// types of the arguments the code wrote.
/// </summary>
internal static class CallDetails
{
    private const string _separator = ", ";

    /// <summary>
    /// What an operation calls: the method of an invocation, the constructor of an object creation (the created type when
    /// it has no constructor of its own, as a struct made with no arguments), or nothing when it is neither.
    /// </summary>
    public static ISymbol? Called(IOperation operation)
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
                return UsePlace.Call(TypesText(invocation.TargetMethod.TypeArguments), PassedTypes(invocation.Arguments));
            case IObjectCreationOperation creation:
                return UsePlace.Call(CreatedTypeArguments(creation), PassedTypes(creation.Arguments));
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
            names.Add(SymbolText.TypeText(type));

        return string.Join(_separator, names);
    }

    /// <summary>
    /// The parameter types that receive an argument the code wrote (or a params array the compiler made of several), in
    /// parameter order. An argument that is the constant null does not count, and neither does a parameter left to its
    /// default.
    /// </summary>
    private static string PassedTypes(ImmutableArray<IArgumentOperation> arguments)
    {
        var names = new List<string>();
        foreach(var argument in arguments)
        {
            if(argument.Parameter == null || !IsWritten(argument) || IsNull(argument.Value))
                continue;

            names.Add(SymbolText.TypeText(argument.Parameter.Type));
        }

        return string.Join(_separator, names);
    }

    private static bool IsWritten(IArgumentOperation argument)
    {
        return argument.ArgumentKind == ArgumentKind.Explicit || argument.ArgumentKind == ArgumentKind.ParamArray;
    }

    private static bool IsNull(IOperation value)
    {
        return value.ConstantValue.HasValue && value.ConstantValue.Value == null;
    }
}