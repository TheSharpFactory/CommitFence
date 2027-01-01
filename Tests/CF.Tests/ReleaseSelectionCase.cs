using System;
using CF.Core.Updates;

namespace CF.Tests;

/// <summary>
/// One release selection test case for <see cref="UpdateReadingTests"/>.
/// </summary>
internal sealed class ReleaseSelectionCase
{
    /// <summary>The reason this release case is tested.</summary>
    public string Why { get; init; }

    /// <summary>The release tag returned by the feed.</summary>
    public string Tag { get; init; }

    /// <summary>The currently running version string.</summary>
    public string Running { get; init; }

    /// <summary>Whether the release includes a checksums asset.</summary>
    public bool WithChecksums { get; init; }

    /// <summary>Whether the release includes a signature asset.</summary>
    public bool WithSignature { get; init; }

    /// <summary>The expected <see cref="UpdateCheckStatus"/> name.</summary>
    public string Status { get; init; }

    /// <summary>The version expected of the offered release; <c>null</c> when none is offered.</summary>
    public Version Offered { get; init; }

    /// <summary>Whether the offered release is expected to be installable.</summary>
    public bool Installable { get; init; }
}