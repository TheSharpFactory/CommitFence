using System;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Ports;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// Checks how the machine's file system treats links: the search for files does not go into one, as the walk of the
/// analysis does not, and the question where a path ends follows a link only while it stays inside the folder asked about.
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

            if(!TestLink.TryFolderLink(link, outside))
                Assert.Skip("this machine does not let a program make a link to a folder");

            try
            {
                var files = new SystemFileSystem();
                var none = Array.Empty<string>();

                Assert.Equal(new string[] { real }, files.FindFiles(under, ".cs", none));
                Assert.Equal(new string[] { Path.Combine(link, "B.cs") }, files.FindFiles(link, ".cs", none));
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// A path through a folder link whose target is inside the folder ends at the file's real path and names the link; a
    /// path beside it passes through no link.
    /// </summary>
    [Fact]
    public void AFolderLinkInsideIsFollowedToTheRealPath()
    {
        using(var folder = new TestFolder())
        {
            var under = Path.Combine(folder.Path, "Under");
            var link = Path.Combine(under, "jin");

            Write(Path.Combine(under, "lib", "L.cs"));
            Write(Path.Combine(under, "src", "A.cs"));

            if(!TestLink.TryFolderLink(link, Path.Combine(under, "lib")))
                Assert.Skip("this machine does not let a program make a link to a folder");

            try
            {
                var answers = new SystemFileSystem().FollowLinks(under, new string[] { "jin/L.cs", "src/A.cs" });

                Assert.Equal(2, answers.Count);
                AssertAnswer(new LinkedPath("jin/L.cs", LinkKind.Inside, "lib/L.cs", "jin"), answers[0]);
                AssertAnswer(new LinkedPath("src/A.cs", LinkKind.None, "src/A.cs", null), answers[1]);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// A chain of two links whose second leads outside the folder ends outside and names the first link. The place outside is
    /// itself a link back into the folder: an answer that read it would end inside.
    /// </summary>
    [Fact]
    public void AChainThatLeadsOutsideIsNotFollowedThere()
    {
        using(var folder = new TestFolder())
        {
            var under = Path.Combine(folder.Path, "Under");
            var outside = Path.Combine(folder.Path, "Outside");
            var second = Path.Combine(under, "c2");
            var first = Path.Combine(under, "c1");

            Write(Path.Combine(under, "lib", "L.cs"));

            var made = TestLink.TryFolderLink(outside, Path.Combine(under, "lib"))
                && TestLink.TryFolderLink(second, outside)
                && TestLink.TryFolderLink(first, second);

            try
            {
                if(!made)
                    Assert.Skip("this machine does not let a program make a link to a folder");

                var answers = new SystemFileSystem().FollowLinks(under, new string[] { "c1/L.cs", "c2/L.cs" });

                AssertAnswer(new LinkedPath("c1/L.cs", LinkKind.Outside, null, "c1"), answers[0]);
                AssertAnswer(new LinkedPath("c2/L.cs", LinkKind.Outside, null, "c2"), answers[1]);
            }
            finally
            {
                TestLink.Remove(first);
                TestLink.Remove(second);
                TestLink.Remove(outside);
            }
        }
    }

    /// <summary>
    /// A link whose target no longer exists cannot be followed to an end.
    /// </summary>
    [Fact]
    public void ALinkWhoseTargetIsGoneHasNoKnownEnd()
    {
        using(var folder = new TestFolder())
        {
            var under = Path.Combine(folder.Path, "Under");
            var gone = Path.Combine(under, "gone");
            var link = Path.Combine(under, "jgone");

            Directory.CreateDirectory(gone);

            if(!TestLink.TryFolderLink(link, gone))
                Assert.Skip("this machine does not let a program make a link to a folder");

            try
            {
                Directory.Delete(gone);

                var answers = new SystemFileSystem().FollowLinks(under, new string[] { "jgone/G.cs" });

                AssertAnswer(new LinkedPath("jgone/G.cs", LinkKind.Unknown, null, "jgone"), answers[0]);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// A file that is a symbolic link to a file inside the folder ends at that file, and a search for files leaves the link
    /// out.
    /// </summary>
    [Fact]
    public void AFileLinkInsideIsFollowedAndASearchLeavesItOut()
    {
        using(var folder = new TestFolder())
        {
            var under = Path.Combine(folder.Path, "Under");
            var real = Path.Combine(under, "lib", "L.cs");
            var link = Path.Combine(under, "src", "F.cs");

            Write(real);
            Directory.CreateDirectory(Path.GetDirectoryName(link));

            if(!TestLink.TryToFile(link, real))
                Assert.Skip("this machine does not let a program make a symbolic link");

            try
            {
                var files = new SystemFileSystem();
                var answers = files.FollowLinks(under, new string[] { "src/F.cs" });

                AssertAnswer(new LinkedPath("src/F.cs", LinkKind.Inside, "lib/L.cs", "src/F.cs"), answers[0]);
                Assert.Equal(new string[] { real }, files.FindFiles(under, ".cs", Array.Empty<string>()));
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    private static void AssertAnswer(LinkedPath expected, LinkedPath answer)
    {
        Assert.Equal(expected.Path, answer.Path);
        Assert.Equal(expected.Kind, answer.Kind);
        Assert.Equal(expected.RealPath, answer.RealPath);
        Assert.Equal(expected.Link, answer.Link);
    }

    private static void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, "class " + Path.GetFileNameWithoutExtension(path) + " { }");
    }
}