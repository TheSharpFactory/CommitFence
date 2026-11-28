using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>What the compiler says of one construct, located by where its syntax starts in the source file.</summary>
internal sealed class ConstructFact
{
    /// <summary>Creates a fact with a path relative to the tree, where the construct starts, its kind and what is said.</summary>
    public ConstructFact(string file, SourcePoint start, string kind, string value)
    {
        File = file;
        Start = start;
        Kind = kind;
        Value = value;
    }

    /// <summary>The path of the source file relative to the tree.</summary>
    public string File { get; }

    /// <summary>The line and column where the construct starts, counted from one.</summary>
    public SourcePoint Start { get; }

    /// <summary>The kind of construct: null-comparison or this-access.</summary>
    public string Kind { get; }

    /// <summary>The operand kind of a comparison with null, or the member kind of a member access written with this.</summary>
    public string Value { get; }
}