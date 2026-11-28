using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

/// <summary>The properties known from the syntax of a switch statement.</summary>
internal static class SwitchStatementProperties
{
    /// <summary>Reads the switch statement's section count.</summary>
    public static IReadOnlyList<Property> Create(SwitchStatementSyntax node)
    {
        return new List<Property>
        {
            new Property(SwitchStatementType.Sections, PropertyKind.Syntax, PropertyValue.FromNumber(node.Sections.Count))
        };
    }
}