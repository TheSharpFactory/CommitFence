namespace CF.App.Tests.Support;

/// <summary>
/// When a fake updater delivers its progress reports.
/// </summary>
public enum ProgressDelivery
{
    /// <summary>Before the install returns.</summary>
    Before,

    /// <summary>Held back until the test delivers them, after the install has returned.</summary>
    After,

    /// <summary>Never.</summary>
    Never
}