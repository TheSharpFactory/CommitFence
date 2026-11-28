using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>A const field declaration as the analyzer wrote it: where it starts and the keys of the fields it declares.</summary>
internal sealed class ConstDeclarationFact
{
    /// <summary>Creates a fact with a path relative to the tree, where the declaration starts and the keys of its fields.</summary>
    public ConstDeclarationFact(string file, SourcePoint start, IReadOnlyList<string> keys)
    {
        File = file;
        Start = start;
        Keys = keys;
    }

    /// <summary>The path of the source file relative to the tree.</summary>
    public string File { get; }

    /// <summary>The line and column where the declaration starts, counted from one.</summary>
    public SourcePoint Start { get; }

    /// <summary>The keys of the fields the declaration declares: each as Type.Member with full names.</summary>
    public IReadOnlyList<string> Keys { get; }
}