namespace CF.Analysis.Style;

/// <summary>
/// What a style check asks of a file, as its preference sets it.
/// </summary>
internal enum StylePreference
{
    /// <summary>At most one blank line in a row, IDE2000.</summary>
    NoMultipleBlankLines,

    /// <summary>A namespace with braces, IDE0160.</summary>
    BlockScopedNamespace,

    /// <summary>A namespace declared for the whole file, IDE0161.</summary>
    FileScopedNamespace,

    /// <summary>Using directives inside the namespace, IDE0065.</summary>
    UsingsInsideNamespace,

    /// <summary>Using directives outside the namespace, IDE0065.</summary>
    UsingsOutsideNamespace,

    /// <summary>Using directives outside the namespace, where an alias may stay inside, IDE0065.</summary>
    UsingsOutsideNamespaceIgnoringAliases,

    /// <summary>The modifiers of a declaration in the order of <see cref="StyleOption.Order" />, IDE0036.</summary>
    ModifiersInOrder,

    /// <summary>A body with braces, under any of the nine IDs of <see cref="BodyOptions" />.</summary>
    BlockBody,

    /// <summary>A body behind an arrow wherever one expression is enough, under the same IDs.</summary>
    ExpressionBody,

    /// <summary>A body behind an arrow where that expression fits on one line, under the same IDs.</summary>
    SingleLineExpressionBody,

    /// <summary>A variable declared with "var", IDE0007.</summary>
    ImplicitType,

    /// <summary>A variable declared with its type written out, IDE0008.</summary>
    ExplicitType,

    /// <summary>Names spelled as a <see cref="NamingRule" /> wants them, IDE1006.</summary>
    Naming
}