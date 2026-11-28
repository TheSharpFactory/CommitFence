using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>The expression type of one compiled switch, located by its keyword in the source file.</summary>
internal sealed class SwitchFact
{
    /// <summary>Creates a fact with a path relative to the tree, a source point and a catalog kind.</summary>
    public SwitchFact(string file, SourcePoint start, string governingKind)
    {
        File = file;
        Start = start;
        GoverningKind = governingKind;
    }

    /// <summary>The path of the source file relative to the tree.</summary>
    public string File { get; }

    /// <summary>The line and column of the switch keyword, counted from one.</summary>
    public SourcePoint Start { get; }

    /// <summary>The catalog's kind of the expression type.</summary>
    public string GoverningKind { get; }
}