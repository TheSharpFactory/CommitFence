using System;
using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Exemptions;

/// <summary>
/// What one file of the Exemptions screen is made of: the file, its rows, how many exemptions it holds, whether it starts open,
/// and what is told when it opens or closes.
/// </summary>
internal sealed class ExemptionFileParts
{
    public ExemptionFileGroup File { get; init; }

    public IReadOnlyList<ExemptionRowViewModel> Rows { get; init; }

    public int TotalInFile { get; init; }

    public bool StartsOpen { get; init; }

    public Action<ExemptionFileViewModel> Toggled { get; init; }
}