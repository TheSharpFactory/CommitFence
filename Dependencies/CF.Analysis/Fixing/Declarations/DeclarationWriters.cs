using System.Collections.Generic;
using CF.CodeGeneration;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The writers of the words that are written through the artifact model: one for each word and each type of declaration that
/// has it. A new word is added to the list of words here and nowhere else.
/// </summary>
internal static class DeclarationWriters
{
    /// <summary>
    /// Makes the writers: the words of the tokens of a declaration, and the two words of its documentation, which add lines of
    /// comment and no token.
    /// </summary>
    public static IReadOnlyList<IPropertyWriter> Create()
    {
        var types = Types();
        var writers = new List<IPropertyWriter>(Create(types, Words()));

        writers.AddRange(Documentation(types));

        return writers;
    }

    /// <summary>Makes the writers for the types and words given.</summary>
    /// <param name="types">The types of declaration.</param>
    /// <param name="words">The words.</param>
    public static IReadOnlyList<IPropertyWriter> Create(IReadOnlyList<DeclarationType> types, IReadOnlyList<IDeclarationWord> words)
    {
        var writers = new List<IPropertyWriter>();

        foreach(var word in words)
        {
            foreach(var type in types)
            {
                if(word.AppliesTo(type.Kind))
                    writers.Add(new DeclarationWriter(type, word));
            }
        }

        return writers;
    }

    /// <summary>The five types of declaration that are written through the model.</summary>
    public static IReadOnlyList<DeclarationType> Types()
    {
        return new List<DeclarationType>
        {
            new ClassDeclarationType(),
            new MethodDeclarationType(),
            new ConstructorDeclarationType(),
            new FieldDeclarationType(),
            new PropertyDeclarationType()
        };
    }

    // documentationPresent for every type; documentationComplete for the two that have parameters: a method and a constructor.
    private static List<IPropertyWriter> Documentation(IReadOnlyList<DeclarationType> types)
    {
        var writers = new List<IPropertyWriter>();

        foreach(var type in types)
        {
            writers.Add(new DocumentationWriter(type, false));
        }

        foreach(var type in types)
        {
            if(type.Kind == ArtifactKind.Method || type.Kind == ArtifactKind.Constructor)
                writers.Add(new DocumentationWriter(type, true));
        }

        return writers;
    }

    private static IReadOnlyList<IDeclarationWord> Words()
    {
        return new List<IDeclarationWord>
        {
            new WrittenAccessWord(),
            new DeclaredAccessWord(),
            new IsPartialWord(),
            new IsOverrideWord(),
            new ModifiersWord()
        };
    }
}