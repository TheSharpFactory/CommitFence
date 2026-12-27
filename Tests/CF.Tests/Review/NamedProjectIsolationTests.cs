using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A review of named files by the real program reads each file on its own with the usings of its own project, whatever files
/// of that project and of others it read before; and it judges the text it read, whatever the disk holds afterwards.
/// </summary>
public sealed class NamedProjectIsolationTests
{
    private static string ForbidsClock { get; } = /*lang=json,strict*/ """
        {
            "id": "CLOCK",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "Read the clock through a service",
            "where": { "target": "System.DateTime.Now" },
            "forbid": true
        }
        """;

    private static string ForbidsStamp { get; } = /*lang=json,strict*/ """
        {
            "id": "STAMP",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "No stamp",
            "where": { "target": "Shop.Order.Stamp" },
            "forbid": true
        }
        """;

    // the global usings and the part of Order that would bind the names of Later, were the two files read together
    private static string Earlier { get; } = """
        global using System;
        global using Clock = System.DateTime;

        namespace Shop;

        public partial class Order
        {
            public object Stamp()
            {
                return DateTime.Now;
            }

            public object StampAgain()
            {
                return Stamp();
            }
        }
        """;

    private static string Later { get; } = """
        namespace Shop;

        public partial class Order
        {
            public object FromSystem()
            {
                return DateTime.Now;
            }

            public object FromAlias()
            {
                return Clock.Now;
            }

            public object FromOtherPart()
            {
                return Stamp();
            }
        }
        """;

    // two blank lines in a row are reported in every file but Plain.cs
    private static string BlankLines { get; } = """
        root = true

        [*.cs]
        dotnet_style_allow_multiple_blank_lines_experimental = false:warning

        [Plain.cs]
        dotnet_style_allow_multiple_blank_lines_experimental = false:none
        """;

    private bool _staysOnDisk;

    /// <summary>
    /// Two projects hold the same two files, and only one of them has ImplicitUsings. With their files named in turns, the
    /// second file of each binds DateTime only by the ImplicitUsings of its project, and never the global alias nor the other
    /// part of its class that the first file declares.
    /// </summary>
    [Fact]
    public void FilesNamedInTurnsAreEachReadAloneWithTheUsingsOfTheirProject()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("in-turns");

            repository.Write("commitfence.json", ReviewSources.Settings(ForbidsClock, ForbidsStamp));
            WriteProject(repository, "On", "enable");
            WriteProject(repository, "Off", "disable");

            var review = sandbox.RunProgram(repository.Folder, "review", "--files", "On/Earlier.cs", "Off/Earlier.cs", "On/Later.cs", "Off/Later.cs");

            // the whole report: On/Later.cs breaks one rule, Off/Later.cs none, and all four files were read
            var expected = new List<string>
            {
                "On/Earlier.cs(10,25): error CLOCK: Read the clock through a service",
                "On/Earlier.cs(15,16): error STAMP: No stamp",
                "Off/Earlier.cs(10,25): error CLOCK: Read the clock through a service",
                "Off/Earlier.cs(15,16): error STAMP: No stamp",
                "On/Later.cs(7,25): error CLOCK: Read the clock through a service",
                "4 of 4 files reviewed: 5 blocking, 0 warning."
            };

            Assert.Equal(expected, TextLines.NonEmpty(review.Output));
            Assert.Equal((int)ExitCode.Blocked, review.ExitCode);
        }
    }

    /// <summary>
    /// Every named file is changed on disk, or is gone, as soon as the review has read it. The first file of a project, the
    /// later ones with and without a style check, and a file with no project are all judged by the text that was read: each
    /// breach is reported once, at its place in that text, and quoted from it.
    /// </summary>
    /// <param name="staysOnDisk">Whether the disk then holds another text, with the same breaches two lines further down; otherwise it holds no file.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NamedFilesAreJudgedByTheTextReadWhateverTheDiskHoldsAfterwards(bool staysOnDisk)
    {
        _staysOnDisk = staysOnDisk;

        using(var harness = new ReviewHarness { FileSystem = new ObservedFileSystem(LeaveAsItIs, ChangeOnDisk) })
        {
            harness.UseCSharp();
            Write(harness, "commitfence.json", ReviewSources.Settings(ForbidsClock, ForbidsStamp));
            Write(harness, ".editorconfig", BlankLines);
            Write(harness, "On/On.csproj", ProjectFile("enable"));
            Write(harness, "On/Earlier.cs", WithGap(Earlier));
            Write(harness, "On/Later.cs", WithGap(Later));
            Write(harness, "On/Plain.cs", WithGap(Later));
            Write(harness, "Loose/Earlier.cs", WithGap(Earlier));

            var result = ReviewNamed(harness, "On/Earlier.cs", "On/Later.cs", "On/Plain.cs", "Loose/Earlier.cs");

            // On/Later.cs has no other clock: the alias and the part of On/Earlier.cs are not its own
            var expected = new List<string>
            {
                "On/Earlier.cs(5,1) IDE2000: ''",
                "On/Earlier.cs(11,25) CLOCK: 'return DateTime.Now;'",
                "On/Earlier.cs(16,16) STAMP: 'return Stamp();'",
                "On/Later.cs(2,1) IDE2000: ''",
                "On/Later.cs(8,25) CLOCK: 'return DateTime.Now;'",
                "On/Plain.cs(8,25) CLOCK: 'return DateTime.Now;'",
                "Loose/Earlier.cs(5,1) IDE2000: ''",
                "Loose/Earlier.cs(11,25) CLOCK: 'return DateTime.Now;'",
                "Loose/Earlier.cs(16,16) STAMP: 'return Stamp();'"
            };

            Assert.Equal(expected, QuotedFindings(result));
            Assert.All(result.Coverage, IsReviewed);
            Assert.Equal(4, result.Coverage.Count);
        }
    }

    private static void LeaveAsItIs(string path)
    {
    }

    private void ChangeOnDisk(string path, string text)
    {
        if(!path.EndsWith(".cs", StringComparison.Ordinal))
            return;

        if(_staysOnDisk)
        {
            File.WriteAllText(path, "// saved again\n\n" + text);
        }
        else
        {
            File.Delete(path);
        }
    }

    private static string WithGap(string source)
    {
        return source.Replace("namespace Shop;\n", "namespace Shop;\n\n", StringComparison.Ordinal);
    }

    private static void Write(ReviewHarness harness, string path, string text)
    {
        var full = Path.Combine(harness.RepositoryFolder, path);

        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, text);
    }

    private static ReviewResult ReviewNamed(ReviewHarness harness, params string[] paths)
    {
        var files = new List<FileToReview>();

        foreach(var path in paths)
        {
            files.Add(new FileToReview(path, Path.Combine(harness.RepositoryFolder, path)));
        }

        return harness.Service().ReviewFiles(Path.Combine(harness.RepositoryFolder, "commitfence.json"), files);
    }

    // each finding with its place and the line the review quotes for it
    private static List<string> QuotedFindings(ReviewResult result)
    {
        var quoted = new List<string>();

        foreach(var finding in result.Findings)
        {
            var source = result.SourceOf(finding);
            var line = Assert.Single(Excerpt.Around(source, finding.Line.Value, 0));

            quoted.Add($"{finding.File}({finding.Line},{finding.Column}) {finding.RuleId}: '{source.AsSpan(line.Start, line.End - line.Start).Trim()}'");
        }

        return quoted;
    }

    private static void IsReviewed(Coverage coverage)
    {
        Assert.True(coverage.Status == CoverageStatus.Reviewed, coverage.What + ": " + coverage.Reason);
    }

    private static string ProjectFile(string implicitUsings)
    {
        return "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <ImplicitUsings>" + implicitUsings + "</ImplicitUsings>\n  </PropertyGroup>\n</Project>\n";
    }

    private static void WriteProject(SandboxRepository repository, string name, string implicitUsings)
    {
        repository.Write(name + "/" + name + ".csproj", ProjectFile(implicitUsings));
        repository.Write(name + "/Earlier.cs", Earlier);
        repository.Write(name + "/Later.cs", Later);
    }
}