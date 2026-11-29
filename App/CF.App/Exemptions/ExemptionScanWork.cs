using System;
using System.Threading;

namespace CF.App.Exemptions;

/// <summary>
/// Runs one scan of the last commit off the interface's thread with its cancellation token.
/// </summary>
internal sealed class ExemptionScanWork
{
    private readonly Func<CancellationToken, ExemptionsReadResult> _read;
    private readonly CancellationToken _cancellationToken;

    public ExemptionScanWork(Func<CancellationToken, ExemptionsReadResult> read, CancellationToken cancellationToken)
    {
        _read = read;
        _cancellationToken = cancellationToken;
    }

    public ExemptionsReadResult Run()
    {
        return _read(_cancellationToken);
    }
}