using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>Whether the compiler's view of one const field declaration needs it as a constant, located where it starts.</summary>
internal sealed class ConstFieldFact
{
    /// <summary>Creates a fact with a path relative to the tree, where the declaration starts and whether it is needed.</summary>
    public ConstFieldFact(string file, SourcePoint start, bool neededAsConstant)
    {
        File = file;
        Start = start;
        NeededAsConstant = neededAsConstant;
    }

    /// <summary>The path of the source file relative to the tree.</summary>
    public string File { get; }

    /// <summary>The line and column where the field declaration starts, counted from one.</summary>
    public SourcePoint Start { get; }

    /// <summary>Whether a place that needs a constant names one of the fields, directly or through other const fields.</summary>
    public bool NeededAsConstant { get; }
}