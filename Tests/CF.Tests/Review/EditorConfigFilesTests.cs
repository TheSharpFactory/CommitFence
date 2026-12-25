using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Analysis.Style;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// Which .editorconfig files a source file gets, and what is read to find them.
/// </summary>
public sealed class EditorConfigFilesTests : IDisposable
{
    private static string Top { get; } = "[*.cs]\nindent_size = 4\n";
    private static string Root { get; } = "root = true\n[*.cs]\nindent_size = 2\n";
    private static string Child { get; } = "[*.cs]\nindent_size = 8\n";

    private readonly string _folder = Path.Combine(TestPaths.Temp, "cf-editorconfig-" + Guid.NewGuid().ToString("N"));
    private readonly string _repository;
    private readonly List<string> _reads = new List<string>();

    private EditorConfigFiles _refused;
    private string _refusedSource;

    /// <summary>
    /// Makes an empty repository folder of this test's own.
    /// </summary>
    public EditorConfigFilesTests()
    {
        _repository = Path.Combine(_folder, "repo");
        Directory.CreateDirectory(_repository);
    }

    /// <summary>
    /// Removes what the test made: the link first, so that nothing behind it is removed through it.
    /// </summary>
    public void Dispose()
    {
        TestLink.Remove(Path.Combine(_repository, "linked"));
        Directory.Delete(_folder, true);
    }

    private string FullPathOf(string relative)
    {
        return Path.GetFullPath(Path.Combine(_repository, relative));
    }

    private void Write(string relative, string text)
    {
        var path = FullPathOf(relative);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }

    private void Record(string path)
    {
        _reads.Add(Path.GetRelativePath(_repository, path).Replace('\\', '/'));
    }

    private void DenyRead(string path)
    {
        throw new UnauthorizedAccessException("Access to the path '" + path + "' is denied.");
    }

    private void Ignore(string path, string text)
    {
    }

    private EditorConfigFiles WorkFiles(IFileSystem fileSystem)
    {
        return new EditorConfigFiles(new WorkFolderFileStore(fileSystem), _repository, EditorConfigStyle.IsRoot);
    }

    private EditorConfigFiles RecordedFiles()
    {
        return WorkFiles(new ObservedFileSystem(Record, Ignore));
    }

    private static string[] Texts(IReadOnlyList<ProjectFileText> configs)
    {
        var texts = new string[configs.Count];

        for(var i = 0; i < configs.Count; i++)
        {
            texts[i] = configs[i].Text;
        }

        return texts;
    }

    private void AskRefused()
    {
        _refused.ForFile(_refusedSource);
    }

    /// <summary>
    /// The walk ends at the nearest file that says root = true, and otherwise at the repository's folder.
    /// </summary>
    [Fact]
    public void TheWalkStopsAtARootFileOrAtTheRepositoryFolder()
    {
        Write("../.editorconfig", Child);
        Write(".editorconfig", Top);
        Write("src/.editorconfig", Root);
        Write("src/deep/.editorconfig", Child);

        var files = RecordedFiles();
        var covered = files.ForFile(FullPathOf("src/deep/more/A.cs"));

        Assert.Equal(new string[] { Root, Child }, Texts(covered));
        Assert.Equal(FullPathOf("src/.editorconfig"), covered[0].Path);
        Assert.Equal(FullPathOf("src/deep/.editorconfig"), covered[1].Path);
        Assert.Equal(new string[] { "src/deep/more/.editorconfig", "src/deep/.editorconfig", "src/.editorconfig" }, _reads);

        // the paths start as the repository's folder was given, however the source path spells that folder
        if(OperatingSystem.IsWindows())
            Assert.Same(covered, files.ForFile(Path.Combine(_repository.ToUpperInvariant(), "src", "deep", "more", "A.cs")));

        _reads.Clear();

        Assert.Equal(new string[] { Top }, Texts(files.ForFile(FullPathOf("other/A.cs"))));
        Assert.Equal(new string[] { "other/.editorconfig", ".editorconfig" }, _reads);

        _reads.Clear();

        Assert.Empty(files.ForFile(FullPathOf("../outside/A.cs")));
        Assert.Empty(_reads);
    }

    /// <summary>
    /// A folder is asked once, also when it has no file, and a new instance asks again.
    /// </summary>
    [Fact]
    public void EachFolderIsReadOnceUntilANewInstanceStarts()
    {
        Write(".editorconfig", Top);

        var files = RecordedFiles();

        files.ForFile(FullPathOf("src/A.cs"));
        files.ForFile(FullPathOf("src/B.cs"));
        files.ForFile(FullPathOf("src/child/C.cs"));
        files.ForFile(FullPathOf("D.cs"));

        Assert.Equal(new string[] { "src/.editorconfig", ".editorconfig", "src/child/.editorconfig" }, _reads);

        Write(".editorconfig", Root);
        Write("src/.editorconfig", Child);

        Assert.Equal(new string[] { Top }, Texts(files.ForFile(FullPathOf("src/A.cs"))));
        Assert.Equal(new string[] { Root, Child }, Texts(RecordedFiles().ForFile(FullPathOf("src/A.cs"))));
    }

    /// <summary>
    /// A review of what git holds gets the tree's files, whatever the working folder holds, and a failure of git is not
    /// taken for a missing file.
    /// </summary>
    [Fact]
    public void AGitTreeGivesItsOwnFilesAndNeverTheWorkingFolders()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("configs");
            var git = new GitCommandLine(sandbox.Runner);
            var location = git.FindRepository(repository.Folder);

            repository.Write(".editorconfig", Top);
            repository.Write("src/A.cs", "class A { }\n");
            repository.Commit("initial");

            var tree = git.ResolveTree(location, "HEAD");

            repository.Write(".editorconfig", Root);
            repository.Write("src/.editorconfig", Child);

            // by the folder git names, as a review does: the sandbox may be reached through a link, which git resolves
            var source = Path.Combine(location.WorkFolder, "src", "A.cs");
            var files = new EditorConfigFiles(new GitTreeFileStore(git, location, tree), location.WorkFolder, EditorConfigStyle.IsRoot);
            var configs = files.ForFile(source);

            Assert.Equal(new string[] { Top }, Texts(configs));
            Assert.Equal(Path.GetFullPath(Path.Combine(location.WorkFolder, ".editorconfig")), configs[0].Path);

            _refused = new EditorConfigFiles(new GitTreeFileStore(git, location, "no-such-tree"), location.WorkFolder, EditorConfigStyle.IsRoot);
            _refusedSource = source;

            Assert.Throws<GitException>(AskRefused);
        }
    }

    /// <summary>
    /// A folder reached through a link is refused even when it holds no file, and nothing behind the link is opened.
    /// </summary>
    [Fact]
    public void APathThroughALinkIsNotRead()
    {
        Write("real/A.cs", "class A { }\n");

        if(!TestLink.TryFolderLink(FullPathOf("linked"), FullPathOf("real")))
            Assert.Skip("this machine does not let a program make a link to a folder");

        _refused = RecordedFiles();
        _refusedSource = FullPathOf("linked/A.cs");

        var failure = Assert.Throws<AnalysisNotReadyException>(AskRefused);

        Assert.StartsWith("linked/.editorconfig is not read", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(_folder, failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_reads);
    }

    /// <summary>
    /// A file that cannot be read stops the check and is named by its path in the repository.
    /// </summary>
    [Fact]
    public void AFileThatCannotBeReadIsNotTakenForAMissingOne()
    {
        Write("src/.editorconfig", Top);

        _refused = WorkFiles(new ObservedFileSystem(DenyRead, Ignore));
        _refusedSource = FullPathOf("src/A.cs");

        var failure = Assert.Throws<AnalysisNotReadyException>(AskRefused);

        Assert.StartsWith("src/.editorconfig cannot be read", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(_folder, failure.Message, StringComparison.OrdinalIgnoreCase);
    }
}