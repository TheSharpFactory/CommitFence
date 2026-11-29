using System.Collections.Generic;
using Avalonia.Controls;

namespace CF.App.Rules.Page;

/// <summary>
/// The lines a token flow laid its items in, and the add button that stands outside them, in the keyword's column, when it did not fit
/// its line.
/// </summary>
internal sealed class FlowResult
{
    public FlowResult(List<FlowLine> lines, Control outside)
    {
        Lines = lines;
        Outside = outside;
    }

    public List<FlowLine> Lines { get; }

    public Control Outside { get; }
}