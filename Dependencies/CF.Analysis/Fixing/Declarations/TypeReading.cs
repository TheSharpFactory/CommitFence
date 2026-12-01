using Microsoft.CodeAnalysis.CSharp.Syntax;
using ModelType = CF.CodeGeneration.TypeInfo;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Reads the type of a field or a property, or the return type of a method, into the type of the model: the text as written.
/// </summary>
internal static class TypeReading
{
    /// <summary>The reason the type cannot be written back, or nothing: a type returned by reference has a token the model has no member for.</summary>
    /// <param name="type">The type as written.</param>
    public static string Reason(TypeSyntax type)
    {
        if(type is RefTypeSyntax byReference)
            return DeclarationReasons.CannotWriteBack(byReference.RefKeyword.Text);

        return null;
    }

    /// <summary>The type as written.</summary>
    /// <param name="type">The type as written.</param>
    public static ModelType Of(TypeSyntax type)
    {
        return new ModelType(SourceTexts.Of(type));
    }

    /// <summary>
    /// The return type of an async method as the model keeps it: the model wraps a type that is not void or Task in a Task, so
    /// the type inside a Task is kept. Any other type is kept as written, and the writer then shows it does not write it back.
    /// </summary>
    /// <param name="type">The return type as written.</param>
    public static ModelType OfAsync(TypeSyntax type)
    {
        if(type is GenericNameSyntax generic && string.CompareOrdinal(generic.Identifier.Text, "Task") == 0 && generic.TypeArgumentList.Arguments.Count == 1)
            return Of(generic.TypeArgumentList.Arguments[0]);

        return Of(type);
    }
}