using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A review without a build on real git and the real program: the rules that need to know what the code means are judged
/// on the lines the change touches, from each changed file alone. These start git and the program, and no build.
/// </summary>
public sealed class QuickMeaningReviewTests
{
    private static string ExamplePath { get; } = "src/Example.cs";

    private static string TupleFree { get; } = """
        namespace Demo;

        public class Pair
        {
            public int First()
            {
                return 1;
            }
        }
        """;

    private static string TupleAdded { get; } = """
        namespace Demo;

        public class Pair
        {
            public int First()
            {
                return 1;
            }

            public object Make()
            {
                return System.Tuple.Create(1, 2);
            }
        }
        """;

    private static string TupleKnownAndOneMore { get; } = """
        namespace Demo;

        public class Pair
        {
            public object Make()
            {
                return System.Tuple.Create(1, 2);
            }

            public int Second()
            {
                return 2;
            }
        }
        """;

    private static string TupleKnown { get; } = """
        namespace Demo;

        public class Pair
        {
            public object Make()
            {
                return System.Tuple.Create(1, 2);
            }
        }
        """;

    private static string Clock { get; } = """
        using Clock = System.DateTime;

        namespace Demo;

        public class Stamp
        {
            public int Now { get; set; }

            public object Read()
            {
                var now = Clock.Now;

                return now;
            }

            public int Own()
            {
                return Now;
            }
        }
        """;

    private static string Unresolved { get; } = """
        namespace Demo;

        public class Caller
        {
            public void Go()
            {
                Other.Thing.Run();
            }
        }
        """;

    private static string ConstUsedElsewhere { get; } = """
        namespace Demo;

        public class Names
        {
            public const string Route = "orders";
        }
        """;

    /// <summary>
    /// A staged line that uses System.Tuple is found at that line by the review without a build, with the hook form and
    /// with the staged form.
    /// </summary>
    /// <param name="form">Either <c>hook</c> or <c>staged</c>.</param>
    [Theory]
    [InlineData("hook")]
    [InlineData("staged")]
    public void ALineAddedThatUsesSystemTupleIsFound(string form)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleFree, TupleAdded);

            var review = RunForm(sandbox, repository, form);
            var location = $"{ExamplePath}({ReviewSources.LineOf(TupleAdded, "Tuple.Create")},";

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.True(review.Output.Contains(location, StringComparison.Ordinal), $"Expected a finding at {location}:{Environment.NewLine}{review.Output}");
            Assert.Contains("CR17-3", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("CR17-3 was not run", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The same use of System.Tuple on a line the change does not touch is not reported: only the lines of the change are judged.
    /// </summary>
    [Fact]
    public void ALineTheChangeDoesNotTouchIsNotJudged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleKnown, TupleKnownAndOneMore);

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.DoesNotContain("CR17-3", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A use of DateTime.Now written through an alias is found, and a property of the file's own class that is also called
    /// Now is not.
    /// </summary>
    [Fact]
    public void DateTimeNowIsFoundThroughAnAliasAndNotAsAPropertyOfAnotherClass()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoDateTimeNow, null, Clock);

            var review = RunForm(sandbox, repository, "hook");
            var found = $"{ExamplePath}({ReviewSources.LineOf(Clock, "Clock.Now")},";
            var own = $"{ExamplePath}({ReviewSources.LineOf(Clock, "return Now;")},";

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.True(review.Output.Contains(found, StringComparison.Ordinal), $"Expected a finding at {found}:{Environment.NewLine}{review.Output}");
            Assert.DoesNotContain(own, review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A type that is declared nowhere in the file gives no fact: the review completes, and it is not reported as incomplete.
    /// </summary>
    [Fact]
    public void ANameThatDoesNotResolveIsNotAnError()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, null, Unresolved);

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.DoesNotContain("incomplete", review.Output, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("CR17-3", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The review makes nothing in the program's data folder and leaves no copy of the index in the repository's git
    /// folder, though it read what the code means.
    /// </summary>
    [Fact]
    public void ReadingWhatTheCodeMeansLeavesNothingInTheDataFolder()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleFree, TupleAdded);

            Assert.False(Directory.Exists(sandbox.DataFolder));

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains("CR17-3", review.Output, StringComparison.Ordinal);

            if(Directory.Exists(sandbox.DataFolder))
                Assert.Empty(Directory.GetFileSystemEntries(sandbox.DataFolder));

            foreach(var path in Directory.EnumerateFiles(Path.Combine(repository.Folder, ".git"), "*", SearchOption.AllDirectories))
            {
                Assert.False(Path.GetFileName(path).StartsWith("commitfence-", StringComparison.Ordinal), "A file of the review was left at " + path);
            }
        }
    }

    /// <summary>
    /// A rule that needs the whole project, whether a const is needed as a constant by another file, is named as not run and
    /// never judged from one file: the const of the file is not reported.
    /// </summary>
    [Fact]
    public void ARuleThatNeedsTheWholeProjectIsNamedAndNotJudged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.FieldNeededAsConstant, null, ConstUsedElsewhere);

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.DoesNotContain("CR19-1", review.Output, StringComparison.Ordinal);
            Assert.Contains("Quick review left out the build", review.Output, StringComparison.Ordinal);
            Assert.Contains("const", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A review of named files without a build judges the whole of each file against the rules that need meaning.
    /// </summary>
    [Fact]
    public void NamedFilesAreJudgedForTheirMeaningWholeAndWithoutABuild()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleKnown, TupleKnownAndOneMore);

            var review = sandbox.RunProgram(repository.Folder, "review", "--files", ExamplePath, "--quick");
            var location = $"{ExamplePath}({ReviewSources.LineOf(TupleKnownAndOneMore, "Tuple.Create")},";

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.True(review.Output.Contains(location, StringComparison.Ordinal), $"Expected a finding at {location}:{Environment.NewLine}{review.Output}");
        }
    }

    /// <summary>
    /// Where the .NET SDK is not found, the review says so, names the file as not judged and is incomplete: it never passes in
    /// silence.
    /// </summary>
    [Fact]
    public void WithNoSdkTheReviewIsIncompleteAndSaysWhy()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "the program finds its own .NET by itself only where it is installed in the usual place");

        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleFree, TupleAdded);
            var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["PATH"] = PathWithoutDotnet(), ["DOTNET_ROOT"] = null };

            var review = sandbox.RunProgramWith(repository.Folder, environment, "review", "--hook", "pre-commit");

            Assert.True(review.ExitCode == 2, $"Expected the review to be incomplete, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains("the .NET SDK was not found on this machine", review.Output, StringComparison.Ordinal);
            Assert.Contains(ExamplePath, review.Output, StringComparison.Ordinal);
            Assert.Contains("not judged: the .NET SDK was not found on this machine", review.Output, StringComparison.Ordinal);
        }
    }

    private static string PathWithoutDotnet()
    {
        var kept = new List<string>();

        var rest = Environment.GetEnvironmentVariable("PATH").AsSpan();

        while(rest.Length > 0)
        {
            var end = rest.IndexOf(Path.PathSeparator);
            var folder = end >= 0 ? rest.Slice(0, end).ToString() : rest.ToString();

            rest = end >= 0 ? rest.Slice(end + 1) : ReadOnlySpan<char>.Empty;

            if(folder.Length > 0 && !File.Exists(Path.Combine(folder, "dotnet.exe")))
                kept.Add(folder);
        }

        return string.Join(Path.PathSeparator, kept);
    }

    private static SandboxRepository Prepare(GitSandbox sandbox, string rule, string before, string after)
    {
        var repository = sandbox.CreateRepository("quick");

        repository.Write("commitfence.json", ReviewSources.Settings(rule));
        if(before != null)
            repository.Write(ExamplePath, before + "\n");

        repository.Commit("base");
        repository.Write(ExamplePath, after + "\n");
        repository.Git("add", ExamplePath);

        return repository;
    }

    private static ProcessResult RunForm(GitSandbox sandbox, SandboxRepository repository, string form)
    {
        if(string.CompareOrdinal(form, "hook") == 0)
            return sandbox.RunProgram(repository.Folder, "review", "--hook", "pre-commit");

        return sandbox.RunProgram(repository.Folder, "review", "--staged", "--quick");
    }
}