using System.Threading;
using CF.Analysis.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Tells whether a public member has its name from an interface that its type implements, so that it cannot be named
/// otherwise.
/// </summary>
/// <remarks>
/// Only the file's own model is asked, which may hold a single file of the project. An interface declared in another file is
/// then not found, and any public member could be there for it.
/// </remarks>
internal static class NamingContracts
{
    /// <summary>
    /// Whether a member implements a member of an interface without naming the interface.
    /// </summary>
    /// <param name="model">The model of the member's file.</param>
    /// <param name="symbol">A public ordinary method, property or event of a class, struct or record.</param>
    /// <returns>True when it does, false when it is known not to, and null when the model does not tell.</returns>
    public static bool? IsImplementation(SemanticModel model, ISymbol symbol)
    {
        if(symbol == null || symbol.ContainingType == null)
            return null;

        var member = DefinitionOf(symbol);

        // an overload has the name as well, so the symbols are compared
        foreach(var contract in member.ContainingType.AllInterfaces)
        {
            foreach(var required in contract.GetMembers(member.Name))
            {
                if(SymbolEqualityComparer.Default.Equals(ImplementationOf(required, member), member))
                    return true;
            }
        }

        return MayImplementUnresolved(model, member) ? null : false;
    }

    // of the two parts of a partial member, the one that stands for it in its type
    private static ISymbol DefinitionOf(ISymbol member)
    {
        var definition = (ISymbol)null;

        if(member is IMethodSymbol method)
        {
            definition = method.PartialDefinitionPart;
        }
        else if(member is IPropertySymbol property)
        {
            definition = property.PartialDefinitionPart;
        }
        else if(member is IEventSymbol declaredEvent)
        {
            definition = declaredEvent.PartialDefinitionPart;
        }

        return definition == null ? member : definition;
    }

    private static ISymbol ImplementationOf(ISymbol required, ISymbol member)
    {
        return member.ContainingType.FindImplementationForInterfaceMember(required);
    }

    /// <summary>
    /// Whether an interface the type lists, or one that such an interface extends, is not known well enough to say that the
    /// member is not there for it. What only a base class lists does not matter: its interfaces are implemented by that class,
    /// or by an override.
    /// </summary>
    private static bool MayImplementUnresolved(SemanticModel model, ISymbol member)
    {
        if(HasUnresolvedInterface(model, member.ContainingType))
            return true;

        foreach(var listed in member.ContainingType.Interfaces)
        {
            if(MayAskFor(model, listed, member))
                return true;

            foreach(var inherited in listed.AllInterfaces)
            {
                if(MayAskFor(model, inherited, member))
                    return true;
            }
        }

        return false;
    }

    private static bool MayAskFor(SemanticModel model, INamedTypeSymbol contract, ISymbol member)
    {
        return HasUnresolvedInterface(model, contract) || HasUnresolvedCounterpart(model, contract, member);
    }

    /// <summary>
    /// Whether one of the types listed after the ":" of a type, in any of its parts in this file, does not resolve and can be
    /// an interface. The symbols do not tell: an interface that is not found can be missing from them.
    /// </summary>
    private static bool HasUnresolvedInterface(SemanticModel model, INamedTypeSymbol type)
    {
        foreach(var reference in type.DeclaringSyntaxReferences)
        {
            if(reference.SyntaxTree != model.SyntaxTree)
                continue;

            if(!(reference.GetSyntax() is TypeDeclarationSyntax declaration) || declaration.BaseList == null)
                continue;

            foreach(var entry in declaration.BaseList.Types)
            {
                // only a class is given arguments
                if(entry is PrimaryConstructorBaseTypeSyntax)
                    continue;

                if(IsUnresolved(model, model.GetTypeInfo(entry.Type).Type, entry.SpanStart))
                    return true;
            }
        }

        return false;
    }

    // the type arguments do not matter here: whatever they are, the members of the interface are known by name
    private static bool IsUnresolved(SemanticModel model, ITypeSymbol listed, int position)
    {
        if(listed == null || listed.TypeKind == TypeKind.Error)
            return true;

        return ErrorBinding.IsGenericWithoutArguments(listed, model, position, CancellationToken.None);
    }

    /// <summary>
    /// Whether a known interface asks for a member of the same name and shape that no other member of the type is found to
    /// implement, while a type that one of the two is written with does not resolve.
    /// </summary>
    private static bool HasUnresolvedCounterpart(SemanticModel model, INamedTypeSymbol contract, ISymbol member)
    {
        foreach(var required in contract.GetMembers(member.Name))
        {
            if(!HasSameShape(required, member) || IsImplementedByTypeItself(required, member))
                continue;

            if(HasUnresolvedSignature(model, required, member) || HasUnresolvedSignature(model, member, member))
                return true;
        }

        return false;
    }

    // the implementation of a base class, or of the interface itself, gives way to a member of the type
    private static bool IsImplementedByTypeItself(ISymbol required, ISymbol member)
    {
        var implementation = ImplementationOf(required, member);

        return implementation != null && SymbolEqualityComparer.Default.Equals(implementation.ContainingType, member.ContainingType);
    }

    // what has to agree whatever the types turn out to be
    private static bool HasSameShape(ISymbol required, ISymbol member)
    {
        if(required.Kind != member.Kind || required.IsStatic != member.IsStatic)
            return false;

        if(!(required is IMethodSymbol requiredMethod) || !(member is IMethodSymbol method))
            return true;

        return requiredMethod.Arity == method.Arity && requiredMethod.Parameters.Length == method.Parameters.Length;
    }

    private static bool HasUnresolvedSignature(SemanticModel model, ISymbol symbol, ISymbol member)
    {
        var position = member.Locations[0].SourceSpan.Start;

        if(symbol is IPropertySymbol property)
            return ErrorBinding.IsBoundWithError(property.Type, model, position, CancellationToken.None);

        if(symbol is IEventSymbol declaredEvent)
            return ErrorBinding.IsBoundWithError(declaredEvent.Type, model, position, CancellationToken.None);

        if(!(symbol is IMethodSymbol method))
            return false;

        foreach(var parameter in method.Parameters)
        {
            if(ErrorBinding.IsBoundWithError(parameter.Type, model, position, CancellationToken.None))
                return true;
        }

        return ErrorBinding.IsBoundWithError(method.ReturnType, model, position, CancellationToken.None);
    }
}