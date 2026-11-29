using System;
using System.IO;
using CF.Adapters.Machine;
using CF.Languages.CSharp.Toolchain;
using Xunit;

namespace CF.Tests;

/// <summary>
/// A file the toolchain keeps for itself is put in place in one step.
/// </summary>
public sealed class OneStepFileTests
{
    /// <summary>
    /// A text put over another leaves the file with the new text and nothing else beside it.
    /// </summary>
    [Fact]
    public void ATextPutOverAnotherLeavesOnlyTheFileWithTheNewText()
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "kept.config");
            var file = new OneStepFile(new SystemFileSystem());

            file.Put(path, "first");
            file.Put(path, "second");

            Assert.Equal("second", File.ReadAllText(path));
            Assert.Equal(path, Assert.Single(Directory.GetFiles(folder.Path)));
        }
    }

    /// <summary>
    /// A file held open by a reader, as another review holds it, is left alone when it already has the text, and the
    /// refusal is passed on when it has another.
    /// </summary>
    [Fact]
    public void AFileHeldOpenIsLeftAloneOnlyWhenItHasTheText()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to replace a file that a reader holds open.");

        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "kept.config");
            var file = new OneStepFile(new SystemFileSystem());

            File.WriteAllText(path, "same");

            using(var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                file.Put(path, "same");

                Assert.Throws<UnauthorizedAccessException>(new OneStepPut(file, path, "other").Run);
            }

            Assert.Equal("same", File.ReadAllText(path));
            Assert.Equal(path, Assert.Single(Directory.GetFiles(folder.Path)));
        }
    }
}