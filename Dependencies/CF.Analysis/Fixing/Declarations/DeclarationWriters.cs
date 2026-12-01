using System.Collections.Generic;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The writers of the words that are written through the artifact model: one for each word and each type of declaration that
/// has it. A new word is added to the list of words here and nowhere else.
/// </summary>
internal static class DeclarationWriters
{
    /// <summary>Makes the writers.</summary>
    public static IReadOnlyList<IPropertyWriter> Create()
    {
        return Create(Types(), Words());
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