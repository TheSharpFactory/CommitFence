namespace CF.Core.Services;

/// <summary>
/// Removes from the data folder what repositories that no longer exist left there.
/// </summary>
public interface ICleanUpService
{
    /// <summary>
    /// At most once a day: removes the private copy of every repository whose git directory is gone, and has each
    /// language drop what it kept for that copy. A copy made before copies recorded their repository is never removed.
    /// </summary>
    /// <returns>How many copies were removed: 0 when the look was not due or nothing was gone.</returns>
    int RemoveGoneCopiesIfDue();
}