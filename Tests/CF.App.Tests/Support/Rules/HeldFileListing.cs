using System.Threading;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// Prepares the rule service of a test so that its listing of .editorconfig waits for a gate the test opens.
/// </summary>
internal sealed class HeldFileListing
{
    private readonly ManualResetEventSlim _gate;

    public HeldFileListing(ManualResetEventSlim gate)
    {
        _gate = gate;
    }

    public void Prepare(RuleServiceDouble service)
    {
        service.FileListingGate = _gate;
    }
}