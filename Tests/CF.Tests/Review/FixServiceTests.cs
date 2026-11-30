using System;
using System.IO;
using System.Text;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Ports;
using CF.Core.Services;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// How <see cref="FixService" /> answers that nothing has a fix yet and applies a previewed fix while preserving line endings and BOMs.
/// </summary>
public sealed class FixServiceTests
{
    /// <summary>
    /// Applying a fix refuses to overwrite a file whose bytes changed since review and writes exact bytes when unchanged.
    /// </summary>
    [Fact]
    public void ApplyRefusesOneChangedByteAndWritesExactBytesOnAMatch()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("write");

            var service = new FixService(new SystemFileSystem());
            var location = new GitCommandLine(sandbox.Runner).FindRepository(repository.Folder);
            var file = Path.Combine(repository.Folder, "Sample.cs");
            var before = WithMark("class Sample { }\r\n");
            var after = WithMark("class Sample\r\n{\r\n}\r\n");
            var fix = new Fix(before, after)
            {
                Repository = location,
                File = "Sample.cs",
                RuleId = "IDE0055",
                Patch = "patch"
            };
            var changed = new byte[before.Length];

            before.CopyTo(changed, 0);
            changed[changed.Length - 1] = (byte)' ';

            File.WriteAllBytes(file, changed);

            Assert.Equal("The file changed after the review. Review again to fix this one.", service.ApplyFix(fix).Reason);
            Assert.Equal(changed, File.ReadAllBytes(file));

            File.WriteAllBytes(file, before);
            Assert.True(service.ApplyFix(fix).Succeeded);
            Assert.Equal(after, File.ReadAllBytes(file));
            Assert.Single(Directory.EnumerateFiles(repository.Folder));
        }
    }

    /// <summary>
    /// No language can fix a finding yet: a finding of a team rule and one of .editorconfig both get the empty answer.
    /// </summary>
    /// <param name="source">What produced the finding.</param>
    [Theory]
    [InlineData(FindingSource.CodeRule)]
    [InlineData(FindingSource.EditorConfig)]
    public void NoFindingHasAFix(FindingSource source)
    {
        var service = new FixService(new SystemFileSystem());
        var location = new RepositoryLocation("work", "work/.git");
        var finding = new Finding
        {
            RuleId = "IDE0011",
            Source = source,
            Severity = Severity.Warn,
            Language = "csharp",
            File = "src/Sample.cs",
            Line = 6,
            Column = 9,
            Message = "Use braces",
            ProjectFile = "src/Sample.csproj"
        };

        var answer = service.SuggestFix(new FixRequest(location, "tree", finding));

        Assert.Equal(new FixAnswer(), answer);
        Assert.Equal("No automatic fix.", answer.NoFixText);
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
}