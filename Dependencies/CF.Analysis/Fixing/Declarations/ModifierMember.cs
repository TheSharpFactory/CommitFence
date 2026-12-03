namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The members of the model that stand for modifiers; the word modifiers changes exactly one of them at a time.
/// </summary>
internal enum ModifierMember
{
    /// <summary>The access modifier.</summary>
    Access,

    /// <summary>Whether the declaration is static.</summary>
    Static,

    /// <summary>Whether a field is readonly.</summary>
    Readonly,

    /// <summary>The inheritance modifier: abstract, sealed, virtual, override or new.</summary>
    Inheritance,

    /// <summary>Whether the declaration is partial.</summary>
    Partial
}