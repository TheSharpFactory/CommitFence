using System;
using System.IO;
using CF.Adapters.Machine;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// Checks that the search for files of the machine's file system does not go into a folder that is a link, as the walk of the
/// analysis does not, so that the note about files git does not track agrees with what was read.
/// </summary>
public sealed class SystemFileSystemLinksTests
{
    /// <summary>
    /// A folder below the folder searched that is a link to a folder outside it is not searched, a plain folder beside it is,
    /// and the folder given is searched even when it is itself a link.
    /// </summary>
    [Fact]
    public void AFileSearchDoesNotGoIntoALinkedFolder()
    {
        using(var folder = new TestFolder())
        {
            var under = Path.Combine(folder.Path, "Under");
            var outside = Path.Combine(folder.Path, "Outside");
            var link = Path.Combine(under, "Linked");
            var real = Path.Combine(under, "Real", "A.cs");
            var other = Path.Combine(outside, "B.cs");

            Directory.CreateDirectory(Path.GetDirectoryName(real));
            Directory.CreateDirectory(outside);
            File.WriteAllText(real, "class A { }");
            File.WriteAllText(other, "class B { }");

            if(!TestLink.TryToFolder(link, outside))
                Assert.Skip("this machine does not let a program make a symbolic link");

            var files = new SystemFileSystem();
            var none = Array.Empty<string>();

            Assert.Equal(new string[] { real }, files.FindFiles(under, ".cs", none));
            Assert.Equal(new string[] { Path.Combine(link, "B.cs") }, files.FindFiles(link, ".cs", none));
        }
    }
}