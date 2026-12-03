using System.IO;
using CF.Adapters.Git;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// Checks that a repository found from a folder reached through a link names its files by the paths git knows.
/// </summary>
public sealed class RepositoryThroughLinkTests
{
    /// <summary>
    /// Git names the repository by its real path; asked from a folder reached through a link, it also gives that folder's
    /// place in the repository, so a file of that folder gets the path git knows. From the top folder the place is empty.
    /// </summary>
    [Fact]
    public void AFolderReachedThroughALinkGivesThePathsGitKnows()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("reached");
            var via = Path.Combine(sandbox.Root, "via");
            var start = Path.Combine(via, "src");

            Directory.CreateDirectory(Path.Combine(repository.Folder, "src"));

            if(!TestLink.TryFolderLink(via, repository.Folder))
                Assert.Skip("this machine does not let a program make a link to a folder");

            try
            {
                var git = new GitCommandLine(sandbox.Runner);
                var fromLink = git.FindRepository(start);
                var fromTop = git.FindRepository(repository.Folder);

                Assert.Equal(fromTop.WorkFolder, fromLink.WorkFolder);
                Assert.Equal(start, fromLink.StartFolder);
                Assert.Equal("src/", fromLink.StartPrefix);
                Assert.Equal("src/A.cs", fromLink.PathOf(Path.Combine(start, "A.cs")));
                Assert.Equal("src", fromLink.PathOf(start));

                Assert.Equal(string.Empty, fromTop.StartPrefix);
                Assert.Equal("src/A.cs", fromTop.PathOf(Path.Combine(repository.Folder, "src", "A.cs")));
            }
            finally
            {
                TestLink.Remove(via);
            }
        }
    }
}