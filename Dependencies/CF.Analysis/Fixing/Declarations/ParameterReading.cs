using System.Collections.Generic;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Reads the parameters of a method or a constructor: the type of each with its own attributes and modifiers as written, its
/// name, and its default value.
/// </summary>
internal static class ParameterReading
{
    /// <summary>The parameters in the order written; nothing when the list is empty.</summary>
    /// <param name="list">The parameter list.</param>
    public static List<MethodParameter> Read(ParameterListSyntax list)
    {
        if(list.Parameters.Count == 0)
            return null;

        var parameters = new List<MethodParameter>();

        foreach(var syntax in list.Parameters)
        {
            var parameter = new MethodParameter
            {
                Name = syntax.Identifier.Text,
                ParamType = TypeOf(syntax)
            };

            if(syntax.Default != null)
                parameter.DefaultValue = SourceTexts.Of(syntax.Default.Value);

            parameters.Add(parameter);
        }

        return parameters;
    }

    // Everything of the parameter before its name: its attributes, its modifiers and its type.
    private static string TypeOf(ParameterSyntax syntax)
    {
        if(syntax.Type == null)
            return string.Empty;

        return SourceTexts.OfSpan(syntax, TextSpan.FromBounds(syntax.GetFirstToken().SpanStart, syntax.Type.Span.End));
    }
}