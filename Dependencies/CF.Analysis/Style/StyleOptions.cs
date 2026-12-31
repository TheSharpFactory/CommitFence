using System;
using System.Collections.Generic;

namespace CF.Analysis.Style;

/// <summary>
/// The style checks as they hold for one source file. A check that is off is null.
/// </summary>
internal sealed class StyleOptions
{
    public static StyleOptions AllOff { get; } = new StyleOptions();

    /// <summary>IDE2000.</summary>
    public StyleOption MultipleBlankLines { get; init; }

    /// <summary>IDE0160 or IDE0161, by what the preference asks for.</summary>
    public StyleOption NamespaceDeclaration { get; init; }

    /// <summary>IDE0065.</summary>
    public StyleOption UsingPlacement { get; init; }

    /// <summary>IDE0036.</summary>
    public StyleOption ModifierOrder { get; init; }

    /// <summary>IDE0021 to IDE0027, IDE0053 and IDE0061. Never null.</summary>
    public BodyOptions Bodies { get; init; } = BodyOptions.AllOff;

    /// <summary>IDE0007 and IDE0008. Never null.</summary>
    public VariableOptions Variables { get; init; } = VariableOptions.AllOff;

    /// <summary>IDE1006: the rules for names, the ones that are turned off included. Empty when none reports. Never null.</summary>
    public IReadOnlyList<NamingRule> Naming { get; init; } = Array.Empty<NamingRule>();

    public bool AreAllOff
    {
        get
        {
            return MultipleBlankLines == null && NamespaceDeclaration == null && UsingPlacement == null && ModifierOrder == null
                && Bodies.AreAllOff && Variables.AreAllOff && Naming.Count == 0;
        }
    }
}