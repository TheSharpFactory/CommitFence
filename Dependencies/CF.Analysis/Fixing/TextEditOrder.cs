using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// Puts changes in the order they stand in the text.
/// </summary>
internal sealed class TextEditOrder : IComparer<TextEdit>
{
    /// <inheritdoc />
    public int Compare(TextEdit left, TextEdit right)
    {
        if(left.Start != right.Start)
            return left.Start.CompareTo(right.Start);

        return left.End.CompareTo(right.End);
    }
}