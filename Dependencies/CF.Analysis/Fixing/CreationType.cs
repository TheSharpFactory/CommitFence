using System.Threading;
using CF.Analysis.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// The type a creation written as <c>new()</c> makes, and the shortest name that binds to that same type where the creation
/// stands, or the reason the type cannot be written there.
/// </summary>
internal sealed class CreationType
{
    private CreationType(ITypeSymbol type, string written)
    {
        Type = type;
        Written = written;
    }

    private CreationType(string reason)
    {
        Reason = reason;
    }

    /// <summary>The type the creation makes; nothing when there is a reason.</summary>
    public ITypeSymbol Type { get; }

    /// <summary>The shortest name that binds to the type at the place; nothing when there is a reason.</summary>
    public string Written { get; }

    /// <summary>Why the place is left alone, in plain words; nothing when the type can be written.</summary>
    public string Reason { get; }

    /// <summary>Whether the type can be written at the place.</summary>
    public bool IsOpen
    {
        get
        {
            return Reason == null;
        }
    }

    /// <summary>Reads the type of the creation at the place.</summary>
    /// <param name="place">The place of a creation written as new().</param>
    public static CreationType Read(Place place)
    {
        var creation = place.Node as ImplicitObjectCreationExpressionSyntax;
        var model = place.Model;

        if(creation == null || model == null)
            return new CreationType(NameReasons.TypeCannotBeResolved());

        var type = MadeBy(model, creation);

        if(ErrorBinding.IsBoundWithError(type, model, creation.SpanStart, CancellationToken.None))
            return new CreationType(NameReasons.TypeCannotBeResolved());

        if(!CanBeWritten(type))
            return new CreationType(NameReasons.TypeCannotBeWritten());

        var written = type.ToMinimalDisplayString(model, creation.SpanStart, SymbolDisplayFormat.MinimallyQualifiedFormat);
        var reason = ReasonWrittenHere(model, creation, type, written);

        if(reason != null)
            return new CreationType(reason);

        return new CreationType(type, written);
    }

    /// <summary>
    /// The type the creation makes, as the compiler says: the type the place asks for, and for a nullable value type the type
    /// inside it. Nothing when the compiler gives none.
    /// </summary>
    /// <param name="model">What the compiler says of the text.</param>
    /// <param name="creation">The creation.</param>
    public static ITypeSymbol MadeBy(SemanticModel model, ImplicitObjectCreationExpressionSyntax creation)
    {
        var info = model.GetTypeInfo(creation);
        var type = info.Type;

        if(type == null || type.TypeKind == TypeKind.Error)
            type = info.ConvertedType;

        if(type != null && type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            return ((INamedTypeSymbol)type).TypeArguments[0];

        return type;
    }

    // An anonymous type has no name, a tuple is written without new, and a type the compiler makes for itself has no name to write.
    private static bool CanBeWritten(ITypeSymbol type)
    {
        if(type.TypeKind == TypeKind.Dynamic || type.TypeKind == TypeKind.Pointer || type.TypeKind == TypeKind.FunctionPointer || type.TypeKind == TypeKind.Array)
            return false;

        if(type.IsTupleType || type.IsImplicitlyDeclared)
            return false;

        return !HoldsAnonymousType(type);
    }

    private static bool HoldsAnonymousType(ITypeSymbol type)
    {
        if(type.IsAnonymousType)
            return true;

        if(type is IArrayTypeSymbol array)
            return HoldsAnonymousType(array.ElementType);

        if(!(type is INamedTypeSymbol named))
            return false;

        foreach(var argument in named.TypeArguments)
        {
            if(HoldsAnonymousType(argument))
                return true;
        }

        return named.ContainingType != null && HoldsAnonymousType(named.ContainingType);
    }

    /// <summary>
    /// The reason a name does not bind, where the creation is, to the very same type; nothing when it does.
    /// </summary>
    /// <param name="model">What the compiler says of the text.</param>
    /// <param name="creation">The creation.</param>
    /// <param name="type">The type the creation makes.</param>
    /// <param name="written">The name written for the type.</param>
    public static string ReasonWrittenHere(SemanticModel model, SyntaxNode creation, ITypeSymbol type, string written)
    {
        var name = SyntaxFactory.ParseTypeName(written);

        if(name.ContainsDiagnostics || string.CompareOrdinal(name.ToFullString(), written) != 0)
            return NameReasons.TypeCannotBeWritten();

        var bound = model.GetSpeculativeTypeInfo(creation.SpanStart, name, SpeculativeBindingOption.BindAsTypeOrNamespace).Type;

        if(bound == null || !SymbolEqualityComparer.Default.Equals(bound, type))
            return NameReasons.TypeWouldMeanAnother(written);

        return null;
    }
}