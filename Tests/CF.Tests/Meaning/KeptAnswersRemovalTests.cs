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
/// The answers kept for a private copy go when the copy is removed, and those of other copies stay.
/// </summary>
public sealed class KeptAnswersRemovalTests
{
    /// <summary>
    /// Removing the answers of one tree folder, named with the other kind of slash, drops its folder of kept files and
    /// leaves the folder of another tree folder in place.
    /// </summary>
    [Fact]
    public void RemovesTheAnswersOfTheGoneFolderAndKeepsTheOthers()
    {
        using(var folder = new TestFolder())
        {
            var kept = new KeptAnswers(new SystemFileSystem(), new TestDataFolder(folder.Path));
            var goneTree = Path.Combine(folder.Path, "gone-1234", "tree");
            var keptTree = Path.Combine(folder.Path, "kept-5678", "tree");
            var noParts = Array.Empty<string>();

            kept.Save("key-of-gone", goneTree, new List<UnitFacts>());
            kept.Save("key-of-kept", keptTree, new List<UnitFacts>());
            kept.RemoveOf(goneTree.Replace('\\', '/'));

            Assert.Null(kept.Find("key-of-gone", goneTree, noParts));
            Assert.NotNull(kept.Find("key-of-kept", keptTree, noParts));
            Assert.False(Directory.Exists(KeptFiles.FolderOf(folder.Path, goneTree)));
            Assert.True(File.Exists(KeptFiles.FileOf(folder.Path, keptTree, "key-of-kept")));
        }
    }
}