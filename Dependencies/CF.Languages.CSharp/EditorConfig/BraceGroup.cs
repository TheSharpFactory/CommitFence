using System.Collections.Generic;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// The bounds and comma positions of one brace-expansion group inside an .editorconfig glob pattern.
/// </summary>
internal sealed class BraceGroup
{
    public BraceGroup(int open, int close, IReadOnlyList<int> commas)
    {
        Open = open;
        Close = close;
        Commas = commas;
    }

    public int Open { get; }

    public int Close { get; }

    public IReadOnlyList<int> Commas { get; }
}