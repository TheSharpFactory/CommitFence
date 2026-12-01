using System.Collections.Generic;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Reads the type parameters of a class or a method with their constraints: a name for each parameter, and the text after the
/// colon of its where clause.
/// </summary>
internal static class GenericReading
{
    /// <summary>Reads the type parameters into the object.</summary>
    /// <param name="parameters">The type parameter list; nothing when there is none.</param>
    /// <param name="clauses">The where clauses.</param>
    /// <param name="model">The object the declaration is read into.</param>
    /// <returns>The reason a type parameter cannot be written back, or nothing.</returns>
    public static string Read(TypeParameterListSyntax parameters, SyntaxList<TypeParameterConstraintClauseSyntax> clauses, PolymorphicDeclarationBase model)
    {
        if(parameters == null)
            return null;

        var list = new GenericParameterList();

        foreach(var syntax in parameters.Parameters)
        {
            if(syntax.AttributeLists.Count > 0)
                return DeclarationReasons.CannotWriteBack(SourceTexts.Of(syntax.AttributeLists[0]));

            if(!syntax.VarianceKeyword.IsKind(SyntaxKind.None))
                return DeclarationReasons.CannotWriteBack(syntax.VarianceKeyword.Text);

            list.Add(new GenericParameter { Name = syntax.Identifier.Text });
        }

        foreach(var clause in clauses)
        {
            ReadConstraint(clause, list);
        }

        model.GenericParams = list;

        return null;
    }

    // A where clause for a name that is not a type parameter has nowhere to go: the written text then lacks it.
    private static void ReadConstraint(TypeParameterConstraintClauseSyntax clause, GenericParameterList list)
    {
        var texts = new List<string>();

        foreach(var constraint in clause.Constraints)
        {
            texts.Add(SourceTexts.Of(constraint));
        }

        foreach(var parameter in list)
        {
            if(string.CompareOrdinal(parameter.Name, clause.Name.Identifier.Text) == 0)
                parameter.Constraint = string.Join(", ", texts);
        }
    }
}