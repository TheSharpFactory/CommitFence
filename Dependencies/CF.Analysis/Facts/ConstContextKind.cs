namespace CF.Analysis.Facts;

/// <summary>Where a name of a const field is written, as far as needing a constant goes.</summary>
internal enum ConstContextKind
{
    /// <summary>Anywhere the value is not needed as a constant, inside nameof and typeof included.</summary>
    None,

    /// <summary>Where the language asks for a constant: an attribute argument, a case label or a constant pattern.</summary>
    Needed,

    /// <summary>The initializer of a const field, which needs the constant only when that field is needed itself.</summary>
    Initializer
}