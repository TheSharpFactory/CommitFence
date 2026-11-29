using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Languages.CSharp.Meaning;
using CF.Tests.Meaning.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>
/// The answers kept for a private copy are compressed, roll within a budget, and replace the layout of one plain file for
/// each key.
/// </summary>
public sealed class KeptAnswersRollingTests
{
    /// <summary>
    /// With a budget that holds two files, saving four trees leaves the two newest.
    /// </summary>
    [Fact]
    public void SavingMoreTreesThanTheBudgetHoldsRemovesTheOldest()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var kept = new KeptAnswers(new SystemFileSystem(), new TestDataFolder(folder.Path), (SizeOfOneFile(folder.Path, tree) * 2) + 10);
            var copy = new KeptCopy(kept, folder.Path, tree);

            copy.SaveAt("one", 1);
            copy.SaveAt("two", 2);
            copy.SaveAt("three", 3);
            copy.SaveAt("four", 4);

            Assert.False(File.Exists(KeptFiles.FileOf(folder.Path, tree, "one")));
            Assert.False(File.Exists(KeptFiles.FileOf(folder.Path, tree, "two")));
            Assert.True(File.Exists(KeptFiles.FileOf(folder.Path, tree, "three")));
            Assert.True(File.Exists(KeptFiles.FileOf(folder.Path, tree, "four")));
        }
    }

    /// <summary>
    /// The two newest files stay even when each alone is over the budget, and the folder of another private copy is not
    /// trimmed by the save of this one.
    /// </summary>
    [Fact]
    public void TheTwoNewestStayWhateverTheirSizeAndOtherCopiesAreUntouched()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var other = Path.Combine(folder.Path, "other");
            var kept = new KeptAnswers(new SystemFileSystem(), new TestDataFolder(folder.Path), 1);

            var copy = new KeptCopy(kept, folder.Path, tree);
            var otherCopy = new KeptCopy(kept, folder.Path, other);

            otherCopy.SaveAt("of-other-1", 1);
            otherCopy.SaveAt("of-other-2", 2);
            otherCopy.SaveAt("of-other-3", 3);
            copy.SaveAt("one", 1);
            copy.SaveAt("two", 2);
            copy.SaveAt("three", 3);

            Assert.False(File.Exists(KeptFiles.FileOf(folder.Path, tree, "one")));
            Assert.True(File.Exists(KeptFiles.FileOf(folder.Path, tree, "two")));
            Assert.True(File.Exists(KeptFiles.FileOf(folder.Path, tree, "three")));
            Assert.Equal(2, Directory.GetFiles(KeptFiles.FolderOf(folder.Path, other)).Length);
        }
    }

    /// <summary>
    /// A plain file of the old layout, directly in the answers folder, is removed by the next save, and nothing inside a
    /// private copy's folder is taken for one.
    /// </summary>
    [Fact]
    public void TheNextSaveRemovesThePlainFilesOfTheOldLayoutOnly()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var other = Path.Combine(folder.Path, "other");
            var answers = Path.Combine(folder.Path, "csharp", "answers");
            var kept = new KeptAnswers(new SystemFileSystem(), new TestDataFolder(folder.Path));

            Directory.CreateDirectory(answers);
            File.WriteAllText(Path.Combine(answers, "old.json"), "{}");
            kept.Save("of-other", other, new List<UnitFacts>());
            File.WriteAllText(Path.Combine(KeptFiles.FolderOf(folder.Path, other), "inside.json"), "{}");

            kept.Save("new", tree, new List<UnitFacts>());

            Assert.False(File.Exists(Path.Combine(answers, "old.json")));
            Assert.True(File.Exists(Path.Combine(KeptFiles.FolderOf(folder.Path, other), "inside.json")));
            Assert.True(File.Exists(KeptFiles.FileOf(folder.Path, other, "of-other")));
            Assert.True(File.Exists(KeptFiles.FileOf(folder.Path, tree, "new")));
        }
    }

    /// <summary>
    /// What is kept is found again, is gzip on disk, and a file that is not gzip is as if it were absent.
    /// </summary>
    [Fact]
    public void KeptAnswersAreFoundAgainAreCompressedAndAFileThatIsNotGzipIsAbsent()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var kept = new KeptAnswers(new SystemFileSystem(), new TestDataFolder(folder.Path));
            var noParts = Array.Empty<string>();

            kept.Save("a-key", tree, new List<UnitFacts>());

            var path = KeptFiles.FileOf(folder.Path, tree, "a-key");
            var firstBytes = File.ReadAllBytes(path);

            Assert.NotNull(kept.Find("a-key", tree, noParts));
            Assert.Equal(0x1F, firstBytes[0]);
            Assert.Equal(0x8B, firstBytes[1]);
            Assert.Contains("\"treeFolder\"", KeptFiles.ReadJson(path), StringComparison.Ordinal);

            File.WriteAllText(path, "this is plain text, not gzip");

            Assert.Null(kept.Find("a-key", tree, noParts));
        }
    }

    /// <summary>
    /// A file whose tree folder is another one is not used, even when it lies under the name of this private copy.
    /// </summary>
    [Fact]
    public void AFileWhoseTreeFolderIsAnotherOneIsNotUsed()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");
            var other = Path.Combine(folder.Path, "other");
            var kept = new KeptAnswers(new SystemFileSystem(), new TestDataFolder(folder.Path));

            kept.Save("a-key", other, new List<UnitFacts>());
            Directory.CreateDirectory(KeptFiles.FolderOf(folder.Path, tree));
            File.Copy(KeptFiles.FileOf(folder.Path, other, "a-key"), KeptFiles.FileOf(folder.Path, tree, "a-key"));

            Assert.Null(kept.Find("a-key", tree, Array.Empty<string>()));
        }
    }

    private static long SizeOfOneFile(string dataFolder, string tree)
    {
        var probeFolder = Path.Combine(dataFolder, "probe");
        var probe = new KeptAnswers(new SystemFileSystem(), new TestDataFolder(probeFolder));

        probe.Save("probe", tree, new List<UnitFacts>());

        return new FileInfo(KeptFiles.FileOf(probeFolder, tree, "probe")).Length;
    }

    private sealed class KeptCopy
    {
        private readonly KeptAnswers _kept;
        private readonly string _dataFolder;
        private readonly string _tree;

        public KeptCopy(KeptAnswers kept, string dataFolder, string tree)
        {
            _kept = kept;
            _dataFolder = dataFolder;
            _tree = tree;
        }

        public void SaveAt(string key, int minute)
        {
            _kept.Save(key, _tree, new List<UnitFacts>());
            File.SetLastWriteTimeUtc(KeptFiles.FileOf(_dataFolder, _tree, key), new DateTime(2026, 1, 1, 0, minute, 0, DateTimeKind.Utc));
        }
    }
}