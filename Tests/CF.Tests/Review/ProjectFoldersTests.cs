using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Review;
using CF.Languages.CSharp.Toolchain;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// Checks where a review looks for the project file of a file: between the file and the repository's folder, each folder once.
/// </summary>
public sealed class ProjectFoldersTests
{
    /// <summary>
    /// A file three folders deep in a repository with no project file lists exactly the folders from its own up to the
    /// repository's, none above, and a file beside it, or higher up in the repository, lists nothing new.
    /// </summary>
    [Fact]
    public void TheSearchStopsAtTheRepositoryAndListsEachFolderOnce()
    {
        using(var folder = new TestFolder())
        {
            var repository = Path.Combine(folder.Path, "repository");
            var second = Path.Combine(repository, "one", "two");
            var deepest = Path.Combine(second, "three");

            Directory.CreateDirectory(deepest);

            var fileSystem = new ObservedFileSystem(ReadsNothing, ReadsNothingAfter);
            var projectFolders = new ProjectFolders(new WorkFolderFileStore(fileSystem), new FakeToolchain());

            Assert.Null(projectFolders.Find(repository, Path.Combine(deepest, "First.cs")));
            Assert.Equal(new string[] { deepest, second, Path.Combine(repository, "one"), repository }, fileSystem.ListedFolders);

            var listed = fileSystem.ListedFolders.Count;

            Assert.Null(projectFolders.Find(repository, Path.Combine(deepest, "Second.cs")));
            Assert.Null(projectFolders.Find(repository, Path.Combine(second, "Third.cs")));
            Assert.Equal(listed, fileSystem.ListedFolders.Count);
        }
    }

    /// <summary>
    /// A folder three folders deep in a repository with no project file lists exactly the folders from its own up to the
    /// repository's, none above; the nearest project folder is found at the folder itself, higher up, or at the repository's
    /// folder, and a folder outside the repository has none and makes no listing.
    /// </summary>
    [Fact]
    public void ASearchFromAFolderStopsAtTheRepositoryAndNeverListsAboveIt()
    {
        using(var folder = new TestFolder())
        {
            var repository = Path.Combine(folder.Path, "repository");
            var first = Path.Combine(repository, "one");
            var second = Path.Combine(first, "two");
            var deepest = Path.Combine(second, "three");
            var outside = Path.Combine(folder.Path, "elsewhere");

            Directory.CreateDirectory(deepest);
            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(folder.Path, "Above.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(outside, "Elsewhere.csproj"), "<Project />");

            var fileSystem = new ObservedFileSystem(ReadsNothing, ReadsNothingAfter);
            var projectFolders = new ProjectFolders(new WorkFolderFileStore(fileSystem), new FakeToolchain());

            Assert.Null(projectFolders.FindForFolder(repository, deepest));
            Assert.Equal(new string[] { deepest, second, first, repository }, fileSystem.ListedFolders);

            fileSystem.ListedFolders.Clear();

            Assert.Null(projectFolders.FindForFolder(repository, second + Path.DirectorySeparatorChar));
            Assert.Null(projectFolders.FindForFolder(repository, outside));
            Assert.Null(projectFolders.FindForFolder(repository, folder.Path));
            Assert.Empty(fileSystem.ListedFolders);

            File.WriteAllText(Path.Combine(first, "One.csproj"), "<Project />");

            var later = new ProjectFolders(new WorkFolderFileStore(new ObservedFileSystem(ReadsNothing, ReadsNothingAfter)), new FakeToolchain());

            Assert.Equal(first, later.FindForFolder(repository, deepest));
            Assert.Equal(first, later.FindForFolder(repository, first));
            Assert.Null(later.FindForFolder(repository, repository));
        }
    }

    /// <summary>
    /// The nearest folder with a project file is found, the one of the repository itself is looked at, and a file outside the
    /// repository has none and makes no listing.
    /// </summary>
    [Fact]
    public void TheNearestProjectFolderIsFoundAndAFileOutsideTheRepositoryHasNone()
    {
        using(var folder = new TestFolder())
        {
            var repository = Path.Combine(folder.Path, "repository");
            var inner = Path.Combine(repository, "App", "Inner");
            var outside = Path.Combine(folder.Path, "elsewhere");

            Directory.CreateDirectory(inner);
            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(repository, "Root.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(outside, "Elsewhere.csproj"), "<Project />");

            var fileSystem = new ObservedFileSystem(ReadsNothing, ReadsNothingAfter);
            var projectFolders = new ProjectFolders(new WorkFolderFileStore(fileSystem), new FakeToolchain());

            Assert.Equal(repository, projectFolders.Find(repository, Path.Combine(inner, "File.cs")));
            Assert.Equal(new string[] { inner, Path.Combine(repository, "App"), repository }, fileSystem.ListedFolders);

            fileSystem.ListedFolders.Clear();

            Assert.Null(projectFolders.Find(repository, Path.Combine(outside, "File.cs")));
            Assert.Empty(fileSystem.ListedFolders);
        }
    }

    /// <summary>
    /// The texts of a project are its project file and the nearest Directory.Build.props and Directory.Build.targets up to the
    /// repository's folder: one at the repository's folder is read, a nearer one wins, and one above the repository is
    /// never read.
    /// </summary>
    [Fact]
    public void TheSharedBuildFilesAreReadUpToTheRepositoryOnly()
    {
        using(var folder = new TestFolder())
        {
            var repository = Path.Combine(folder.Path, "repository");
            var project = Path.Combine(repository, "src", "App");

            Directory.CreateDirectory(project);
            File.WriteAllText(Path.Combine(folder.Path, "Directory.Build.targets"), "<Project />");
            File.WriteAllText(Path.Combine(repository, "Directory.Build.props"), "<Project />");
            File.WriteAllText(Path.Combine(repository, "src", "Directory.Build.props"), "<Project />");
            File.WriteAllText(Path.Combine(project, "App.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");

            var projectFolders = new ProjectFolders(new WorkFolderFileStore(new SystemFileSystem()), new CSharpToolchain());
            var read = new List<string>();

            foreach(var text in projectFolders.TextsOf(repository, project, project))
            {
                read.Add(text.Path);
            }

            Assert.Equal(new string[] { Path.Combine(project, "App.csproj"), Path.Combine(repository, "src", "Directory.Build.props") }, read);
        }
    }

    private static void ReadsNothing(string path)
    {
    }

    private static void ReadsNothingAfter(string path, string text)
    {
    }
}