using System;
using CF.Core.Services;

namespace CF.App.Exemptions;

/// <summary>
/// Opens the source file at one exemption line when its row action is invoked.
/// </summary>
internal sealed class ExemptionLineAction
{
    private readonly Action<ExemptionEntry> _openLine;
    private readonly ExemptionEntry _entry;

    public ExemptionLineAction(Action<ExemptionEntry> openLine, ExemptionEntry entry)
    {
        _openLine = openLine;
        _entry = entry;
    }

    public void Run()
    {
        _openLine(_entry);
    }
}