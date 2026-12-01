using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ModelType = CF.CodeGeneration.TypeInfo;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// When a documentation comment has to tell what a method returns. The writer of the model writes it for every type but
/// <c>void</c> and a type named <c>Task</c>; the reader of the code asks for it for every type but <c>void</c>, and a name that
/// ends in <c>Task</c> or <c>ValueTask</c> without type arguments. Where the two differ, the comment is the reader's.
/// </summary>
internal static class ReturnsRule
{
    private static string TaskName { get; } = "Task";

    private static string ValueTaskName { get; } = "ValueTask";

    /// <summary>The return type as the model writes the returned value of the comment: the one given when the reader and the model agree, else one that makes the model agree with the reader.</summary>
    /// <param name="current">The return type of the object of the model.</param>
    /// <param name="syntax">The return type as written in the code.</param>
    public static ModelType For(ModelType current, TypeSyntax syntax)
    {
        var wanted = IsRequired(syntax);
        var written = !current.IsVoid && !current.IsTask;

        if(wanted == written)
            return current;

        if(wanted)
            return new ModelType(SourceTexts.Of(syntax));

        return ModelType.Void;
    }

    /// <summary>Whether the reader of the code asks for a returns element: the method returns a value.</summary>
    /// <param name="syntax">The return type as written in the code.</param>
    public static bool IsRequired(TypeSyntax syntax)
    {
        if(syntax is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword))
            return false;

        var identifier = RightmostName(syntax) as IdentifierNameSyntax;

        if(identifier == null)
            return true;

        var name = identifier.Identifier.ValueText;

        if(string.CompareOrdinal(name, TaskName) == 0)
            return false;

        return string.CompareOrdinal(name, ValueTaskName) != 0;
    }

    private static SimpleNameSyntax RightmostName(TypeSyntax type)
    {
        if(type is SimpleNameSyntax simple)
            return simple;

        if(type is QualifiedNameSyntax qualified)
            return qualified.Right;

        if(type is AliasQualifiedNameSyntax aliased)
            return aliased.Name;

        return null;
    }
}