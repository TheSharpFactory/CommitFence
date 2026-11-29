using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Updates;

namespace CF.Core.Services;

/// <summary>
/// Removes the private copies of repositories that are gone, once a day at most.
/// </summary>
/// <remarks>
/// The day's look counts whatever it finds, so a machine with nothing to remove is not asked again at every start.
/// </remarks>
public sealed class CleanUpService : ICleanUpService
{
    private readonly IPrivateCopies _copies;
    private readonly ICleanUpRecord _record;
    private readonly IClock _clock;
    private readonly IReadOnlyList<ILanguage> _languages;

    /// <summary>
    /// Creates the service.
    /// </summary>
    /// <param name="copies">The private copies in the data folder.</param>
    /// <param name="record">When the last look was made.</param>
    /// <param name="clock">The clock that says whether a look is due.</param>
    /// <param name="languages">The languages, each of which may have kept something for a copy.</param>
    public CleanUpService(IPrivateCopies copies, ICleanUpRecord record, IClock clock, IReadOnlyList<ILanguage> languages)
    {
        ArgumentNullException.ThrowIfNull(copies);
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(languages);
        _copies = copies;
        _record = record;
        _clock = clock;
        _languages = languages;
    }

    /// <inheritdoc />
    public int RemoveGoneCopiesIfDue()
    {
        var now = _clock.Now.UtcDateTime;

        if(!UpdateSchedule.IsCheckDue(_record.LastRunUtc, now))
            return 0;

        _record.Save(now);

        var removed = _copies.RemoveGone();

        foreach(var copy in removed)
        {
            Forget(copy.Key);
        }

        return removed.Count;
    }

    private void Forget(string treeFolder)
    {
        foreach(var language in _languages)
        {
            if(language.Toolchain != null)
                language.Toolchain.Forget(treeFolder);
        }
    }
}