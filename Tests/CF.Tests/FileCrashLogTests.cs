using System;
using System.IO;
using System.Runtime.InteropServices;
using CF.Adapters.Machine;
using Xunit;

namespace CF.Tests;

/// <summary>
/// The crash log: what an entry holds, what it leaves out, how many entries the file keeps, and that writing never throws. Every
/// test writes into a scratch folder, never into the data folder of the machine.
/// </summary>
public sealed class FileCrashLogTests
{
    private static readonly DateTimeOffset _moment = new DateTimeOffset(2026, 11, 28, 9, 30, 15, TimeSpan.Zero);

    /// <summary>
    /// An entry holds the time, the version, the operating system and the exception with its type, message and stack.
    /// </summary>
    [Fact]
    public void EntryHoldsTimeVersionSystemAndException()
    {
        using(var folder = new TestFolder())
        {
            var log = new FileCrashLog(new FixedDataFolder(folder.Path), new FixedClock(_moment), "3.1.4.1");
            var exception = Thrown("the review broke");

            var written = log.Write(exception);
            var text = File.ReadAllText(log.Location);

            Assert.True(written);
            Assert.Contains("2026-11-28T09:30:15", text, StringComparison.Ordinal);
            Assert.Contains("Version: 3.1.4.1", text, StringComparison.Ordinal);
            Assert.Contains(RuntimeInformation.OSDescription, text, StringComparison.Ordinal);
            Assert.Contains("System.InvalidOperationException: the review broke", text, StringComparison.Ordinal);
            Assert.Contains("   at ", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The entry carries no environment variable: the value of PATH, which every machine has, is not in it.
    /// </summary>
    [Fact]
    public void EntryHoldsNoEnvironmentVariable()
    {
        using(var folder = new TestFolder())
        {
            var log = new FileCrashLog(new FixedDataFolder(folder.Path), new FixedClock(_moment), "3.1.4.1");
            var path = Environment.GetEnvironmentVariable("PATH");

            log.Write(Thrown("the review broke"));
            var text = File.ReadAllText(log.Location);

            Assert.False(string.IsNullOrEmpty(path));
            Assert.DoesNotContain(path, text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The log keeps the newest entries only: after more writes than it keeps, the oldest are gone, the newest are there, and the
    /// file holds exactly as many entries as the cap.
    /// </summary>
    [Fact]
    public void KeepsOnlyTheNewestEntries()
    {
        using(var folder = new TestFolder())
        {
            var log = new FileCrashLog(new FixedDataFolder(folder.Path), new FixedClock(_moment), "3.1.4.1");
            var writes = FileCrashLog.EntriesKept + 7;

            for(var i = 1; i <= writes; i++)
            {
                log.Write(Thrown("failure number " + i + " of the run"));
            }

            var text = File.ReadAllText(log.Location);

            Assert.Equal(FileCrashLog.EntriesKept, CountEntries(text));
            Assert.DoesNotContain("failure number 1 of the run", text, StringComparison.Ordinal);
            Assert.DoesNotContain("failure number 7 of the run", text, StringComparison.Ordinal);
            Assert.Contains("failure number 8 of the run", text, StringComparison.Ordinal);
            Assert.Contains("failure number " + writes + " of the run", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// An error whose text is longer than an entry keeps is cut, and the entry says how much was left out.
    /// </summary>
    [Fact]
    public void CutsAnErrorTextThatIsTooLong()
    {
        using(var folder = new TestFolder())
        {
            var log = new FileCrashLog(new FixedDataFolder(folder.Path), new FixedClock(_moment), "3.1.4.1");
            var message = new string('x', FileCrashLog.ErrorCharactersKept * 3);

            log.Write(Thrown(message));
            var text = File.ReadAllText(log.Location);

            Assert.True(text.Length < FileCrashLog.ErrorCharactersKept + 1000);
            Assert.Contains("more characters were cut", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A log that cannot be written (the data folder is a file) says so by returning false and never throws.
    /// </summary>
    [Fact]
    public void WritingNeverThrows()
    {
        using(var folder = new TestFolder())
        {
            var blocked = Path.Combine(folder.Path, "not-a-folder");

            File.WriteAllText(blocked, "a file where the folder should be");
            var log = new FileCrashLog(new FixedDataFolder(blocked), new FixedClock(_moment), "3.1.4.1");

            var written = log.Write(Thrown("the review broke"));

            Assert.False(written);
        }
    }

    private static InvalidOperationException Thrown(string message)
    {
        try
        {
            throw new InvalidOperationException(message);
        }
        catch(InvalidOperationException exception)
        {
            return exception;
        }
    }

    private static int CountEntries(string text)
    {
        var count = 0;
        var remaining = text.AsSpan();

        while(true)
        {
            var found = remaining.IndexOf("=== CommitFence crash ".AsSpan(), StringComparison.Ordinal);

            if(found < 0)
                return count;

            count++;
            remaining = remaining.Slice(found + 1);
        }
    }
}