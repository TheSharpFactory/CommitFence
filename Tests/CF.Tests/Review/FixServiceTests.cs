using System;
using System.IO;
using System.Linq;
using System.Text;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Ports;
using CF.Core.Services;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// How <see cref="FixService" /> suggests and applies formatting fixes while preserving line endings, BOMs, and tree state.
/// </summary>
public sealed class FixServiceTests
{
    private static string Source { get; } = "src/Sample.cs";
    private static string Sibling { get; } = "src/Sibling.cs";
    private static string Project { get; } = "src/Sample.csproj";
    private static readonly string[] _buildArguments = new string[] { "build", Project, "--no-restore", "--disable-build-servers" };

    /// <summary>
    /// Applying a fix refuses to overwrite a file whose bytes changed since review and writes exact bytes when unchanged.
    /// </summary>
    [Fact]
    public void ApplyRefusesOneChangedByteAndWritesExactBytesOnAMatch()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("write");

            var setup = Services(sandbox, repository);
            var file = Path.Combine(repository.Folder, "Sample.cs");
            var before = WithMark("class Sample { }\r\n");
            var after = WithMark("class Sample\r\n{\r\n}\r\n");
            var fix = new Fix(before, after)
            {
                Repository = setup.Location,
                File = "Sample.cs",
                RuleId = "IDE0055",
                Patch = "patch"
            };
            var changed = before.ToArray();

            changed[changed.Length - 1] = (byte)' ';

            File.WriteAllBytes(file, changed);

            Assert.Equal("The file changed after the review. Review again to fix this one.", setup.Service.ApplyFix(fix).Reason);
            Assert.Equal(changed, File.ReadAllBytes(file));

            File.WriteAllBytes(file, before);
            Assert.True(setup.Service.ApplyFix(fix).Succeeded);
            Assert.Equal(after, File.ReadAllBytes(file));
            Assert.Single(Directory.EnumerateFiles(repository.Folder));
        }
    }

    /// <summary>
    /// A fix that changes only line endings describes the CRLF-to-LF change with an empty patch and writes LF bytes.
    /// </summary>
    [Fact]
    public void ALineEndingOnlyFixIsDescribedAndWritesTheExactBytes()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("line-endings");

            repository.Write(".gitattributes", "*.cs text eol=crlf\n");
            var before = "class Sample { }\r\n"u8.ToArray();
            var file = Path.Combine(repository.Folder, Source);

            repository.Write(Source, "class Sample { }\r\n");
            var commit = repository.Commit("add source with CRLF checkout");

            var setup = Services(sandbox, repository, new FormatterRunner("line endings", sandbox.Runner, Source, Sibling));
            var tree = repository.Git("rev-parse", commit + "^{tree}");

            var fix = setup.Service.SuggestFix(new FixRequest(setup.Location, tree, Finding("IDE0055"))).Fix;

            Assert.NotNull(fix);
            Assert.Empty(fix.Patch);
            Assert.Equal("The fix changes only the line endings of this file (CRLF to LF).", fix.ByteChanges);
            Assert.Equal(before, fix.Before.ToArray());
            Assert.Equal(before, File.ReadAllBytes(Path.Combine(setup.Store.MoveTo(setup.Location, tree), Source)));
            Assert.True(setup.Service.ApplyFix(fix).Succeeded);
            Assert.Equal("class Sample { }\n"u8.ToArray(), fix.After.ToArray());
            Assert.Equal(fix.After.ToArray(), File.ReadAllBytes(file));
        }
    }

    /// <summary>
    /// Lines inserted by the formatter inherit the original file's LF line ending style.
    /// </summary>
    [Fact]
    public void LinesTheFormatterAddsKeepTheFileLineEnding()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("added-lines");

            repository.Write(Source, "class Sample { }\n");
            var commit = repository.Commit("add source with LF");

            var setup = Services(sandbox, repository, new FormatterRunner("added lines", sandbox.Runner, Source, Sibling));
            var tree = repository.Git("rev-parse", commit + "^{tree}");

            var fix = setup.Service.SuggestFix(new FixRequest(setup.Location, tree, Finding("IDE0011"))).Fix;

            Assert.NotNull(fix);
            Assert.Equal("class Sample\n{\n}\n"u8.ToArray(), fix.After.ToArray());
            Assert.Empty(fix.ByteChanges);
        }
    }

    /// <summary>
    /// Suggesting a fix restores the private snapshot tree cleanly after success, failure, timeout, or extra modified files.
    /// </summary>
    /// <param name="outcome">The simulated formatter outcome under test.</param>
    [Theory]
    [InlineData("success")]
    [InlineData("error")]
    [InlineData("timeout")]
    [InlineData("second file")]
    [InlineData("new file")]
    public void SuggestionRestoresTheReviewedTree(string outcome)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("preview");

            repository.Write(Source, "reviewed source\n");
            repository.Write(Sibling, "reviewed sibling\n");
            var commit = repository.Commit("original source");

            var setup = Services(sandbox, repository, new FormatterRunner(outcome, sandbox.Runner, Source, Sibling));
            var tree = repository.Git("rev-parse", commit + "^{tree}");
            var folder = setup.Store.MoveTo(setup.Location, tree);

            var answer = setup.Service.SuggestFix(new FixRequest(setup.Location, tree, Finding("IDE0011")));

            Assert.Equal(string.CompareOrdinal(outcome, "success") == 0, answer.Fix != null);
            Assert.Equal(string.CompareOrdinal(outcome, "success") != 0, answer.Reason != null);
            Assert.Equal("reviewed source\n", File.ReadAllText(Path.Combine(folder, Source)));
            Assert.Equal("reviewed sibling\n", File.ReadAllText(Path.Combine(folder, Sibling)));
            Assert.Empty(setup.Store.ReadChangedFiles(setup.Location));
            Assert.Empty(setup.Store.ReadUntrackedFiles(setup.Location));
        }
    }

    /// <summary>
    /// Running the real SDK formatter fixes multiple diagnostics in the target file while preserving BOM, CRLF, and sibling files.
    /// </summary>
    [Fact]
    public void SdkFixesBothSuggestionsInOneFileAndLeavesTheSiblingAlone()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("sdk");

            repository.Write(Project, ReviewSources.ProjectFile);
            repository.Write(".editorconfig", "root = true\n[*.cs]\ncharset = utf-8-bom\nend_of_line = crlf\ncsharp_prefer_braces = true:suggestion\ndotnet_diagnostic.IDE0011.severity = suggestion\n");
            var source = """
            namespace Demo;
            public static class Sample
            {
                public static int Count(int value)
                {
                    if (value < 0)
                        value++;
                    if (value > 0)
                        value--;
                    return value;
                }
            }
            """.ReplaceLineEndings("\r\n");

            File.WriteAllBytes(Path.Combine(repository.Folder, Source), WithMark(source));
            repository.Write(Sibling, source.Replace("class Sample", "class Sibling", StringComparison.Ordinal));
            var commit = repository.Commit("add two brace suggestions");

            var setup = Services(sandbox, repository);
            var tree = repository.Git("rev-parse", commit + "^{tree}");
            var folder = setup.Store.MoveTo(setup.Location, tree);
            var packages = Directory.CreateDirectory(Path.Combine(sandbox.Root, "empty-feed")).FullName;
            var restore = sandbox.Run("dotnet", folder, new string[] { "restore", Project, "--source", packages, "--disable-build-servers" });

            Assert.True(restore.ExitCode == 0, restore.Output + restore.Error);
            var build = sandbox.Run("dotnet", folder, _buildArguments);

            Assert.True(build.ExitCode == 0, build.Output + build.Error);

            var answer = setup.Service.SuggestFix(new FixRequest(setup.Location, tree, Finding("IDE0011")));

            Assert.True(answer.Fix != null, answer.Reason);
            Assert.Equal(2, CountPatchLines(answer.Fix.Patch, "+        {"));
            Assert.DoesNotContain("Sibling.cs", answer.Fix.Patch, StringComparison.Ordinal);
            Assert.Equal(WithMark(source), answer.Fix.Before.ToArray());
            var fixedBytes = answer.Fix.After.ToArray();

            Assert.True(fixedBytes.AsSpan().StartsWith(Encoding.UTF8.Preamble));
            Assert.DoesNotContain('\n', Encoding.UTF8.GetString(fixedBytes).Replace("\r\n", string.Empty, StringComparison.Ordinal));
            Assert.Equal(source.Replace("class Sample", "class Sibling", StringComparison.Ordinal), File.ReadAllText(Path.Combine(folder, Sibling)));
            Assert.Equal(new FixAnswer(), setup.Service.SuggestFix(new FixRequest(setup.Location, tree, Finding("IDE1006"))));
        }
    }

    private static int CountPatchLines(string patch, string expectedLine)
    {
        var count = 0;
        var remaining = patch.AsSpan();

        while(true)
        {
            var end = remaining.IndexOf('\n');
            var line = (end < 0 ? remaining : remaining.Slice(0, end)).TrimEnd('\r');

            if(line.SequenceEqual(expectedLine))
                count++;

            if(end < 0)
                break;

            remaining = remaining.Slice(end + 1);
        }

        return count;
    }

    private static Finding Finding(string id)
    {
        return new Finding
        {
            RuleId = id,
            Source = FindingSource.EditorConfig,
            Severity = Severity.Warn,
            Language = "csharp",
            Project = "Sample",
            TargetFramework = "net11.0",
            File = Source,
            Line = 6,
            Column = 9,
            Message = "Use braces",
            ProjectFile = Project,
            BuildFramework = "net11.0"
        };
    }

    private static byte[] WithMark(string text)
    {
        var preamble = Encoding.UTF8.Preamble;
        var content = Encoding.UTF8.GetBytes(text);
        var bytes = new byte[preamble.Length + content.Length];

        preamble.CopyTo(bytes.AsSpan());
        content.CopyTo(bytes.AsSpan(preamble.Length));
        return bytes;
    }

    private static FixServiceSetup Services(GitSandbox sandbox, SandboxRepository repository, IProcessRunner formatter = null)
    {
        var data = new FolderOfTest(sandbox.DataFolder);
        var files = new SystemFileSystem();
        var store = new GitSnapshotStore(sandbox.Runner, data);
        var runner = formatter != null ? formatter : sandbox.Runner;
        var service = new FixService(new Core.Code.ILanguage[] { new CSharpLanguage(runner, files, data) }, store, new FileReviewLock(data), files);
        var location = new GitCommandLine(sandbox.Runner, data).FindRepository(repository.Folder);

        return new FixServiceSetup(store, service, location);
    }
}