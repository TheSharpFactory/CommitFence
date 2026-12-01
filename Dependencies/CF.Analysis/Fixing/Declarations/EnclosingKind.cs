namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The kind of the type a declaration stands in.
/// </summary>
internal enum EnclosingKind
{
    /// <summary>No type: the declaration is a type directly in a namespace or in the file.</summary>
    None,

    /// <summary>A class.</summary>
    Class,

    /// <summary>A struct.</summary>
    Struct,

    /// <summary>A record, or a record class.</summary>
    RecordClass,

    /// <summary>A record struct.</summary>
    RecordStruct,

    /// <summary>An interface.</summary>
    Interface
}