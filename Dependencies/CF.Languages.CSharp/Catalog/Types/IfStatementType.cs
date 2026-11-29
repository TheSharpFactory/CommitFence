using System.Collections.Generic;
using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The if-statement artifact type.
/// </summary>
internal static class IfStatementType
{
    public static string ElseBody { get; } = "elseBody";

    private static readonly string[] _elseBodies = { CSharpNames.None, "if", "block", "statement" };

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            Syntax(CSharpNames.StatementsInBody, PropertyValueType.Number, "How many statements the body holds, braces or not. The body is the branch taken when the condition holds; an else branch is not part of it. A body without braces holds one statement.", NoValues),
            Syntax(CSharpNames.BodyFitsOnOneLine, PropertyValueType.Boolean, "Whether what is inside the body, from the first token of its first statement to the last token of its last one, sits on one line. The braces and comments are not counted. An empty body fits.", NoValues),
            Syntax(CSharpNames.FitsOnOneLine, PropertyValueType.Boolean, "Whether the whole if statement, from the if keyword to the end of its last branch, sits on one line.", NoValues),
            Syntax(CSharpNames.Braces, PropertyValueType.Boolean, "Whether the body is written inside braces.", NoValues),
            Syntax(CSharpNames.IsElseIf, PropertyValueType.Boolean, "Whether this if statement is the one after an else.", NoValues),
            Syntax(CSharpNames.HasElse, PropertyValueType.Boolean, "Whether an else follows the body.", NoValues),
            CoverageSyntax(ElseBody, PropertyValueType.Text, "What follows the else: none when there is no else, if for an else if, block when the else body is in braces, or statement for an else body without braces.", _elseBodies),
            Syntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the if statement takes, from the if keyword to its end.", NoValues)
        };

        return new ArtifactType(CSharpNames.IfStatement, "An if statement. Each else if is an if statement of its own, and it is found where the if keyword after the else is.", properties);
    }
}