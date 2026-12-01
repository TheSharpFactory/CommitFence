using System.Threading;
using CF.CodeGeneration;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The one class that calls the writer of the artifact model. The writer is one static buffer, so each call starts a file,
/// writes the declaration and takes the text inside one lock.
/// </summary>
internal static class ModelWriter
{
    private static readonly Lock _gate = new Lock();

    private static int IndentSize { get; } = 4;

    /// <summary>The text the model writes for a class: its head, as far as the opening brace.</summary>
    /// <param name="declaration">The class.</param>
    public static string Class(ClassDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.OpenClass(declaration);

            return CSharpFile.ToString();
        }
    }

    /// <summary>The text the model writes for a method: its head, with the semicolon of a method that has no body.</summary>
    /// <param name="declaration">The method.</param>
    public static string Method(MethodDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.DeclareMethod(declaration);

            return CSharpFile.ToString();
        }
    }

    /// <summary>The text the model writes for a constructor: its head, with no body.</summary>
    /// <param name="declaration">The constructor.</param>
    public static string Constructor(ConstructorDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.Constructor(declaration);

            return CSharpFile.ToString();
        }
    }

    /// <summary>The text the model writes for a field: the whole declaration, with its semicolon.</summary>
    /// <param name="declaration">The field.</param>
    public static string Field(FieldDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.Field(declaration);

            return CSharpFile.ToString();
        }
    }

    /// <summary>The text the model writes for a property: its head, as far as the opening brace.</summary>
    /// <param name="declaration">The property.</param>
    public static string Property(PropertyDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.OpenProperty(declaration);

            return CSharpFile.ToString();
        }
    }
}