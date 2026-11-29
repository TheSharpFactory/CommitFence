using CF.Core.Services;

namespace CF.App.Tests.Support.Exemptions;

/// <summary>
/// The scan of exemptions a test sets: every scan the screen asks for gets the one answer this holds.
/// </summary>
internal sealed class FixedExemptionScan
{
    private readonly ExemptionScan _scan;

    public FixedExemptionScan(ExemptionScan scan)
    {
        _scan = scan;
    }

    public ExemptionScan Answer()
    {
        return _scan;
    }
}