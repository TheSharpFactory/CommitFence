using CF.App.Exemptions;

namespace CF.App.Tests.Support.Dashboard;

/// <summary>
/// The condition a test waits for after a rule of the product opens the Exemptions screen: its list is shown.
/// </summary>
internal sealed class ExemptionsListShown
{
    private readonly ExemptionsViewModel _exemptions;

    public ExemptionsListShown(ExemptionsViewModel exemptions)
    {
        _exemptions = exemptions;
    }

    public bool IsMet()
    {
        return _exemptions.ShowsList;
    }
}