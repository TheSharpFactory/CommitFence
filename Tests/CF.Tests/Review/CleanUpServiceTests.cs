using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Services;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The daily look for private copies of repositories that are gone: when it runs, and what it tells the languages.
/// </summary>
public sealed class CleanUpServiceTests
{
    private static readonly DateTimeOffset _now = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    private readonly RecordingPrivateCopies _copies = new RecordingPrivateCopies();
    private readonly MemoryCleanUpRecord _record = new MemoryCleanUpRecord();
    private readonly FakeToolchain _toolchain = new FakeToolchain();

    /// <summary>
    /// A look that is due removes the gone copies, has the language's toolchain forget each copy's tree folder, keeps the
    /// time of the look and says how many copies went.
    /// </summary>
    [Fact]
    public void ALookThatIsDueRemovesTheCopiesAndHasTheLanguagesForgetThem()
    {
        _copies.Gone["D:/data/one-1234/tree"] = new RepositoryLocation("D:/work/one", "D:/work/one/.git");
        _copies.Gone["D:/data/two-5678/tree"] = new RepositoryLocation("D:/work/two", "D:/work/two/.git");

        var removed = CreateService().RemoveGoneCopiesIfDue();

        Assert.Equal(2, removed);
        Assert.Equal(1, _copies.Looks);
        Assert.Contains("D:/data/one-1234/tree", _toolchain.Forgotten);
        Assert.Contains("D:/data/two-5678/tree", _toolchain.Forgotten);
        Assert.Equal(_now.UtcDateTime, _record.LastRunUtc);
    }

    /// <summary>
    /// A look made an hour ago is not made again: nothing is asked of the copies and the record keeps its time.
    /// </summary>
    [Fact]
    public void ALookMadeAnHourAgoIsNotMadeAgain()
    {
        var hourAgo = _now.UtcDateTime.AddHours(-1);

        _record.LastRunUtc = hourAgo;
        _copies.Gone["D:/data/one-1234/tree"] = new RepositoryLocation("D:/work/one", "D:/work/one/.git");

        var removed = CreateService().RemoveGoneCopiesIfDue();

        Assert.Equal(0, removed);
        Assert.Equal(0, _copies.Looks);
        Assert.Empty(_toolchain.Forgotten);
        Assert.Equal(hourAgo, _record.LastRunUtc);
    }

    /// <summary>
    /// A look with nothing gone still counts as the day's look, so the next start does not look again.
    /// </summary>
    [Fact]
    public void ALookThatFindsNothingStillCountsForTheDay()
    {
        var service = CreateService();

        var first = service.RemoveGoneCopiesIfDue();
        var second = service.RemoveGoneCopiesIfDue();

        Assert.Equal(0, first);
        Assert.Equal(0, second);
        Assert.Equal(1, _copies.Looks);
    }

    private CleanUpService CreateService()
    {
        var languages = new List<ILanguage> { new TestLanguage(_toolchain) };

        return new CleanUpService(_copies, _record, new FixedClock(_now), languages);
    }
}