using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Tells which of the three preferences decides for a variable: the one for built-in types, else the one for a value that
/// names its type, else the one for the rest. A preference that is off still decides, by asking for nothing.
/// </summary>
/// <remarks>
/// The model may hold a single file of the project. A call it cannot find leaves several kinds possible, and none of them
/// is then taken for the answer.
/// </remarks>
internal static class VariableCategory
{
    private static readonly int _builtIn = 1;
    private static readonly int _apparent = 2;
    private static readonly int _elsewhere = 4;

    private static string ConversionPrefix { get; } = "To";

    /// <summary>
    /// The check that decides for a variable.
    /// </summary>
    /// <param name="options">The checks of the file.</param>
    /// <param name="type">The type of the variable.</param>
    /// <param name="initializer">The value of a local declaration; null for any other variable, which has no apparent type.</param>
    /// <param name="model">The model of the file.</param>
    /// <returns>The check; null when it is off or when the kind of the variable is not known.</returns>
    public static StyleOption Select(VariableOptions options, ITypeSymbol type, ExpressionSyntax initializer, SemanticModel model)
    {
        var possible = PossibleFor(options, type, initializer, model);

        if(possible == _builtIn)
            return options.BuiltIn;

        if(possible == _apparent)
            return options.Apparent;

        return possible == _elsewhere ? options.Elsewhere : null;
    }

    /// <summary>
    /// Whether the kind of a variable is not known and one of the kinds it can be would ask for a change.
    /// </summary>
    /// <param name="options">The checks of the file.</param>
    /// <param name="written">The type as written, or "var", without "ref".</param>
    /// <param name="initializer">The value of a local declaration; null for any other variable.</param>
    /// <param name="model">The model of the file.</param>
    /// <returns>True when the missing code matters.</returns>
    public static bool IsUncertain(VariableOptions options, TypeSyntax written, ExpressionSyntax initializer, SemanticModel model)
    {
        var possible = PossibleFor(options, model.GetTypeInfo(written).Type, initializer, model);

        if(possible == _builtIn || possible == _apparent || possible == _elsewhere)
            return false;

        return IsAskedFor(options, possible, VariableTypeSafety.IsImplicit(written, model) ? StylePreference.ExplicitType : StylePreference.ImplicitType);
    }

    /// <summary>
    /// Whether a variable declared with "var" can be of a kind that asks for its type, when the type of its value is not
    /// known: what the model gives for it then tells nothing about the kind.
    /// </summary>
    /// <param name="options">The checks of the file.</param>
    /// <param name="initializer">The value.</param>
    /// <param name="model">The model of the file.</param>
    /// <returns>True when the missing code matters.</returns>
    public static bool CanAskForType(VariableOptions options, ExpressionSyntax initializer, SemanticModel model)
    {
        return IsAskedFor(options, PossibleFor(options, null, initializer, model), StylePreference.ExplicitType);
    }

    // whether one of the possible kinds would ask for the change
    private static bool IsAskedFor(VariableOptions options, int possible, StylePreference change)
    {
        return ((possible & _builtIn) != 0 && Asks(options.BuiltIn, change))
            || ((possible & _apparent) != 0 && Asks(options.Apparent, change))
            || ((possible & _elsewhere) != 0 && Asks(options.Elsewhere, change));
    }

    private static bool Asks(StyleOption option, StylePreference change)
    {
        return option != null && option.Choice == change;
    }

    private static int PossibleFor(VariableOptions options, ITypeSymbol type, ExpressionSyntax initializer, SemanticModel model)
    {
        var core = CoreOf(type);

        if(IsKeywordType(core))
            return _builtIn;

        // a type that has a name but does not resolve is no keyword
        var possible = VariableTypeSafety.IsNameless(core) ? _builtIn : 0;

        if(initializer == null)
            return possible | _elsewhere;

        var isApparent = IsApparent(ValueIn(initializer), type, options.PreferBuiltInVar, model);

        if(!isApparent.HasValue)
            return possible | _apparent | _elsewhere;

        return possible | (isApparent.Value ? _apparent : _elsewhere);
    }

    // as the SDK does: one "ref", then one "checked" or "unchecked", then any parentheses
    private static ExpressionSyntax ValueIn(ExpressionSyntax initializer)
    {
        var value = initializer is RefExpressionSyntax reference ? reference.Expression : initializer;

        return VariableTypeSafety.WithoutParentheses(value is CheckedExpressionSyntax guarded ? guarded.Expression : value);
    }

    /// <summary>
    /// The type inside arrays, pointers and nullable values.
    /// </summary>
    private static ITypeSymbol CoreOf(ITypeSymbol type)
    {
        while(type != null)
        {
            var inner = InnerOf(type);

            if(inner == null)
                return type;

            type = inner;
        }

        return null;
    }

    private static ITypeSymbol InnerOf(ITypeSymbol type)
    {
        if(type is IArrayTypeSymbol array)
            return array.ElementType;

        if(type is IPointerTypeSymbol pointer)
            return pointer.PointedAtType;

        if(type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            return named.TypeArguments[0];

        return null;
    }

    private static bool IsKeywordType(ITypeSymbol type)
    {
        if(type == null)
            return false;

        if(type.IsNativeIntegerType)
            return true;

        switch(type.SpecialType)
        {
            case SpecialType.System_Object:
            case SpecialType.System_Void:
            case SpecialType.System_Boolean:
            case SpecialType.System_Char:
            case SpecialType.System_SByte:
            case SpecialType.System_Byte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Decimal:
            case SpecialType.System_Single:
            case SpecialType.System_Double:
            case SpecialType.System_String:
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Whether a value names its own type.
    /// </summary>
    /// <param name="value">The value, or a part of a tuple. As in the SDK, a part in parentheses or "checked" names nothing.</param>
    /// <param name="type">The type of the variable or of that part; null when it is not known.</param>
    /// <param name="preferBuiltInVar">Whether literals count: the SDK goes by the preference for built-in types.</param>
    /// <param name="model">The model of the file.</param>
    /// <returns>Null when the model does not know the method that is called.</returns>
    private static bool? IsApparent(ExpressionSyntax value, ITypeSymbol type, bool preferBuiltInVar, SemanticModel model)
    {
        if(value is LiteralExpressionSyntax)
            return preferBuiltInVar;

        if(value is TupleExpressionSyntax tuple)
            return IsApparentTuple(tuple, type, preferBuiltInVar, model);

        if(value is ObjectCreationExpressionSyntax || value is ArrayCreationExpressionSyntax || value is DefaultExpressionSyntax)
            return true;

        if(value is CastExpressionSyntax || value.IsKind(SyntaxKind.AsExpression) || value.IsKind(SyntaxKind.IsExpression))
            return true;

        ExpressionSyntax receiver = null;

        while(value is ConditionalAccessExpressionSyntax access)
        {
            receiver = access.Expression;
            value = access.WhenNotNull;
        }

        return value is InvocationExpressionSyntax call ? IsApparentCall(call, receiver, type, model) : false;
    }

    private static bool? IsApparentTuple(TupleExpressionSyntax tuple, ITypeSymbol type, bool preferBuiltInVar, SemanticModel model)
    {
        var isKnown = true;
        var parts = type is INamedTypeSymbol named && named.IsTupleType && named.TupleElements.Length == tuple.Arguments.Count ? named.TupleElements : default;

        for(var i = 0; i < tuple.Arguments.Count; i++)
        {
            var isApparent = IsApparent(tuple.Arguments[i].Expression, parts.IsDefault ? null : parts[i].Type, preferBuiltInVar, model);

            if(!isApparent.HasValue)
            {
                isKnown = false;
            }
            else if(!isApparent.Value)
            {
                return false;
            }
        }

        return isKnown ? true : null;
    }

    /// <summary>
    /// Whether a call names its type: a static method that makes what it is called on, or "To" and the name of the type it
    /// returns. Only the name after a dot counts, so a method called by its bare name never does.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="receiver">What stands before the last "?." of the value; null without one.</param>
    /// <param name="type">The type of the variable; null when it is not known.</param>
    /// <param name="model">The model of the file.</param>
    /// <returns>Null when the model does not know enough of the method.</returns>
    private static bool? IsApparentCall(InvocationExpressionSyntax call, ExpressionSyntax receiver, ITypeSymbol type, SemanticModel model)
    {
        var isDotted = call.Expression.IsKind(SyntaxKind.SimpleMemberAccessExpression);

        if(!isDotted && !(call.Expression is MemberBindingExpressionSyntax))
            return false;

        if(isDotted)
            receiver = ((MemberAccessExpressionSyntax)call.Expression).Expression;

        // the SDK takes nothing from a call on an array, a pointer or a type parameter, whatever the method. Where that type
        // rests on a call that is open, the one that is meant can return another
        var receiverType = model.GetTypeInfo(receiver).Type;

        if(receiverType != null && !(receiverType is INamedTypeSymbol))
            return CanBeConversion(NameOf(call.Expression), type) && IsReceiverOpen(receiver, model) ? null : false;

        var owner = isDotted ? model.GetSymbolInfo(receiver).Symbol : null;
        var method = model.GetSymbolInfo(call).Symbol as IMethodSymbol;
        var name = method == null ? NameOf(call.Expression) : method.Name;

        if(!VariableTypeSafety.IsNameless(type) && !VariableTypeSafety.IsNameless(model.GetTypeInfo(call).Type))
        {
            // where no overload fits, a change is only safe if the one that is meant returns the type of the variable
            var returned = method == null ? type : method.ReturnType;

            // what a type itself is asked for is a static method
            return IsConversion(name, returned) ? true : IsMadeBy(owner as ITypeSymbol, returned);
        }

        var canBeFactory = isDotted && CanBeFactory(receiver, owner, type);

        return canBeFactory || CanBeConversion(name, type) ? null : false;
    }

    /// <summary>
    /// Whether what a method is called on rests on a call for which no method fits, in front of a "?." included.
    /// </summary>
    private static bool IsReceiverOpen(ExpressionSyntax receiver, SemanticModel model)
    {
        var settled = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        if(VariableTypeSafety.RestsOnOpenCall(receiver, model, settled))
            return true;

        for(var node = receiver.Parent; node is ExpressionSyntax; node = node.Parent)
        {
            if(node is ConditionalAccessExpressionSyntax access && VariableTypeSafety.RestsOnOpenCall(access.Expression, model, settled))
                return true;
        }

        return false;
    }

    private static string NameOf(ExpressionSyntax called)
    {
        var name = called is MemberAccessExpressionSyntax access ? access.Name : ((MemberBindingExpressionSyntax)called).Name;

        return name.Identifier.ValueText;
    }

    // the name alone counts, without type arguments; that of an array is empty, so "To" is enough for one
    private static bool IsConversion(string name, ITypeSymbol returned)
    {
        var isNullable = returned is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        var target = isNullable ? ((INamedTypeSymbol)returned).TypeArguments[0].Name : returned.Name;

        return IsNamedAsConversion(name) && name.AsSpan(ConversionPrefix.Length).SequenceEqual(target);
    }

    private static bool IsNamedAsConversion(string name)
    {
        return name.StartsWith(ConversionPrefix, StringComparison.Ordinal);
    }

    // for a method that is not found: the variable has the type it returns, or no change is safe
    private static bool CanBeConversion(string name, ITypeSymbol type)
    {
        return VariableTypeSafety.IsNameless(type) ? IsNamedAsConversion(name) : IsConversion(name, type);
    }

    /// <summary>
    /// Whether a type names what its static method makes: itself, or a generic type of the same name and namespace when it
    /// has no type arguments, as in "Tuple.Create(1, 2)". The SDK leaves out the tasks, whose type is not easily seen.
    /// </summary>
    /// <param name="owner">The type the method is called on; null for a value.</param>
    /// <param name="made">The type of what is made.</param>
    /// <returns>Null when only the name of what is made is known, and it fits.</returns>
    private static bool? IsMadeBy(ITypeSymbol owner, ITypeSymbol made)
    {
        if(VariableTypeSafety.SameType(owner, made))
            return true;

        if(!(owner is INamedTypeSymbol container) || !(made is INamedTypeSymbol result))
            return false;

        if(container.TypeArguments.Length > 0 || result.TypeArguments.Length == 0 || string.CompareOrdinal(container.Name, result.Name) != 0)
            return false;

        if(IsTaskName(result.Name))
            return false;

        if(result.TypeKind == TypeKind.Error)
            return null;

        return SymbolEqualityComparer.Default.Equals(container.ContainingNamespace, result.ContainingNamespace);
    }

    private static bool IsTaskName(string name)
    {
        return string.CompareOrdinal(name, nameof(Task)) == 0 || string.CompareOrdinal(name, nameof(ValueTask)) == 0;
    }

    private static bool CanBeFactory(ExpressionSyntax receiver, ISymbol owner, ITypeSymbol type)
    {
        if(owner is ITypeSymbol known)
        {
            var isMade = VariableTypeSafety.IsNameless(type) ? null : IsMadeBy(known, type);

            return !isMade.HasValue || isMade.Value;
        }

        // a variable or a member that resolves has no static methods
        return owner == null && IsName(receiver);
    }

    private static bool IsName(ExpressionSyntax receiver)
    {
        while(receiver is MemberAccessExpressionSyntax access && access.IsKind(SyntaxKind.SimpleMemberAccessExpression))
        {
            receiver = access.Expression;
        }

        return receiver is NameSyntax;
    }
}