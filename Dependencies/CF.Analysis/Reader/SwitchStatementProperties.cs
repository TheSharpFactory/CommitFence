using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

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