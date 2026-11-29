using System;
using System.Threading.Tasks;

namespace CF.App.Tests.Support.Updates;

/// <summary>
/// The opening of an address in the browser: it keeps the address it was asked to open and opens nothing.
/// </summary>
internal sealed class RecordedOpenUri
{
    /// <summary>
    /// The address the app was asked to open, or null when it was not asked to.
    /// </summary>
    public Uri Opened { get; private set; }

    /// <summary>
    /// Asks to open an address.
    /// </summary>
    /// <param name="uri">The address to open.</param>
    /// <returns>A task that is already complete.</returns>
    public Task Open(Uri uri)
    {
        Opened = uri;

        return Task.CompletedTask;
    }
}