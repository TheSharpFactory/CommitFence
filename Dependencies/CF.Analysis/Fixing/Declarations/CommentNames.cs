using System.Collections.Generic;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// What a declaration read into the model is given before the model writes its comment: the summary, which is one empty line,
/// and the names the way the reader of the code compares them, without the at sign of a name such as <c>@event</c>.
/// </summary>
internal static class CommentNames
{
    /// <summary>The summary the comment is written with: one empty line, which the model writes as an empty paragraph.</summary>
    public static List<string> EmptySummary()
    {
        return new List<string> { string.Empty };
    }

    /// <summary>Gives each parameter of the object the name the code reads it by.</summary>
    /// <param name="parameters">The parameters of the object; nothing when it has none.</param>
    /// <param name="list">The parameter list the object was read from.</param>
    public static void Use(List<MethodParameter> parameters, ParameterListSyntax list)
    {
        if(parameters == null)
            return;

        for(var i = 0; i < parameters.Count && i < list.Parameters.Count; i++)
        {
            parameters[i].Name = list.Parameters[i].Identifier.ValueText;
        }
    }

    /// <summary>Gives each type parameter of the object the name the code reads it by.</summary>
    /// <param name="genericParams">The type parameters of the object; nothing when it has none.</param>
    /// <param name="list">The type parameter list the object was read from.</param>
    public static void Use(GenericParameterList genericParams, TypeParameterListSyntax list)
    {
        if(genericParams == null || list == null)
            return;

        for(var i = 0; i < genericParams.Count && i < list.Parameters.Count; i++)
        {
            genericParams[i].Name = list.Parameters[i].Identifier.ValueText;
        }
    }
}