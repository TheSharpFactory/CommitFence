using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using CF.Core.Collections;
using CF.Core.Texts;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The whole-folder review on real git, and the push and the range review that must agree on code that does not compile.
/// These start git and the program.
/// </summary>
public sealed class WholeRealGitTests
{
    private static string Library { get; } = """
        namespace Library;

        public static class Greeter
        {
            public static string Hello(string name)
            {
                return "Hello " + name;
            }

            public static int Old()
            {
                return 1;
            }
        }
        """;

    private static string LibraryWithoutOld { get; } = """
        namespace Library;

        public static class Greeter
        {
            public static string Hello(string name)
            {
                return "Hello " + name;
            }
        }
        """;

    private static string Consumer { get; } = """
        namespace Consumer;

        public static class Use
        {
            public static string Run()
            {
                return Library.Greeter.Hello("x");
            }

            public static int Legacy()
            {
        #if NET9_0
                return Library.Greeter.Old();
        #else
                return 0;
        #endif
            }
        }
        """;

    /// <summary>
    /// Running <c>review --all</c> judges the files git lists as the working folder holds them, reports nothing of a file
    /// git does not track, says so, and leaves local work intact.
    /// </summary>
    [Fact]
    public void WholeReviewJudgesTheWorkingFolderAndPreservesLocalWork()
    {
        var breach = ReviewSources.Class("Core", ReviewSources.Add, ReviewSources.SignBad);

        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("whole");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", ReviewSources.Class("Core", ReviewSources.Add, ReviewSources.SignOk)), new FileText("src/Old.cs", ReviewSources.Class("Old", ReviewSources.Add, ReviewSources.SignBad)));
            repository.Commit("a clean file and a committed breach");
            repository.LeaveWorkInProgress();
            repository.Write("src/Core.cs", breach);
            repository.Write("src/Old.cs", ReviewSources.Class("Old", ReviewSources.Add, ReviewSources.SignOk));
            repository.Write("docs/staged.txt", "a staged edit\n");
            repository.Git("add", "docs/staged.txt");
            repository.Write("src/Extra.cs", ReviewSources.Class("Extra", ReviewSources.SignBad));
            var stateBefore = repository.CaptureDeveloperState();

            var review = sandbox.RunProgram(repository.Folder, "review", "--all");

            Assert.Equal(1, review.ExitCode);
            Assert.StartsWith($"src/Core.cs({ReviewSources.LineOf(breach, "if(x > 0)")},", Assert.Single(FindingsIn(review.Output)), StringComparison.Ordinal);
            Assert.DoesNotContain("Old.cs", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("Extra.cs", review.Output, StringComparison.Ordinal);
            Assert.Contains("A file git does not track is not part of this review.", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("not committed", review.Output, StringComparison.Ordinal);
            Assert.Equal(stateBefore, repository.CaptureDeveloperState());
        }
    }

    /// <summary>
    /// A renamed library file breaks a multi-targeted consumer. Neither the push hook nor a range review of the same commits
    /// makes a build: the push is not stopped, both report no finding and both name the compiler's errors as left out.
    /// </summary>
    [Fact]
    public void APushAndARangeReviewAgreeAndLeaveOutTheCompileError()
    {
        Assert.SkipUnless(HasReferencePackOf("9."), "the targeting pack of net9.0 is not installed, and a review never fetches packages, so the fixture cannot target net9.0");
        using(var sandbox = new GitSandbox())
        {
            sandbox.InstallProgram();
            var repository = sandbox.CreateRepository("acceptance");

            repository.Write("Library/Library.csproj", ProjectOf("net9.0;net11.0", null));
            repository.Write("Consumer/Consumer.csproj", ProjectOf("net9.0;net11.0", "Library"));
            repository.Write("Library/Greeter.cs", Library + "\n");
            repository.Write("Consumer/Use.cs", Consumer + "\n");
            repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.Team010));
            repository.Write(".gitignore", "bin/\nobj/\n");
            repository.InstallTeamHook();
            repository.Commit("initial");
            repository.Git("push", "-q", "--no-verify", "origin", "main");

            // a clean push through the hook
            repository.Write("Library/Extra.cs", "namespace Library;\n\npublic static class Extra\n{\n    public static int Two()\n    {\n        return 2;\n    }\n}\n");
            var warmTip = repository.Commit("a clean change");
            var warm = sandbox.RunGit(repository.Folder, "push", "origin", "main");

            Assert.Equal(0, warm.ExitCode);
            Assert.Equal("refs/heads/main " + warmTip, repository.RemoteRefs());

            // the push under test renames a source file that the project picks up by wildcard and removes a member that an
            // untouched project uses on one of its two frameworks
            repository.Git("mv", "Library/Greeter.cs", "Library/Salutation.cs");
            repository.Write("Library/Salutation.cs", LibraryWithoutOld + "\n");
            var brokenTip = repository.Commit("Greeter.cs is renamed and Old() is removed");

            var push = sandbox.RunGit(repository.Folder, "push", "origin", "main");
            var range = sandbox.RunProgram(repository.Folder, "review", "--base", warmTip, "--head", brokenTip);

            var hookText = push.Output + push.Error;

            // no build, so the compiler's error is not found and the push is not stopped
            Assert.True(push.ExitCode == 0, "the hook said: " + hookText);
            Assert.Equal("refs/heads/main " + brokenTip, repository.RemoteRefs());
            Assert.Empty(FindingsIn(hookText));
            Assert.DoesNotContain("CS0117", hookText, StringComparison.Ordinal);

            // the range review of the same commits agrees
            Assert.Equal(0, range.ExitCode);
            Assert.Empty(FindingsIn(range.Output));
            Assert.DoesNotContain("CS0117", range.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A finding as the program prints it: the file with its line and column, the severity, the rule and the message.
    /// </summary>
    private static List<string> FindingsIn(string text)
    {
        var findings = new List<string>();
        var remaining = text.AsSpan();

        while(remaining.Length > 0)
        {
            var line = TextPieces.TakeNext(ref remaining, '\n').TrimEnd('\r');

            if(IsFindingLine(line))
                findings.Add(line.ToString());
        }

        StableSort.Sort(findings, string.CompareOrdinal);
        return findings;
    }

    private static bool IsFindingLine(ReadOnlySpan<char> line)
    {
        if(line.IsEmpty || char.IsWhiteSpace(line[0]))
            return false;

        var locationEnd = line.IndexOf("): ", StringComparison.Ordinal);

        if(locationEnd < 0 || !HasLineAndColumn(line.Slice(0, locationEnd)))
            return false;

        var detail = line.Slice(locationEnd + 3);

        if(!detail.StartsWith("error ", StringComparison.Ordinal) && !detail.StartsWith("warning ", StringComparison.Ordinal))
            return false;

        var idAndMessage = detail.Slice(detail.IndexOf(' ') + 1);
        var idEnd = idAndMessage.IndexOf(": ", StringComparison.Ordinal);

        if(idEnd <= 0)
            return false;

        foreach(var character in idAndMessage.Slice(0, idEnd))
        {
            if(char.IsWhiteSpace(character))
                return false;
        }

        return true;
    }

    private static bool HasLineAndColumn(ReadOnlySpan<char> location)
    {
        var opening = location.LastIndexOf('(');

        if(opening <= 0)
            return false;

        var lineAndColumn = location.Slice(opening + 1);
        var comma = lineAndColumn.IndexOf(',');

        return comma > 0 && IsNumber(lineAndColumn.Slice(0, comma)) && IsNumber(lineAndColumn.Slice(comma + 1));
    }

    private static bool IsNumber(ReadOnlySpan<char> text)
    {
        if(text.IsEmpty)
            return false;

        foreach(var character in text)
        {
            if(!char.IsDigit(character))
                return false;
        }

        return true;
    }

    private static string ProjectOf(string frameworks, string reference)
    {
        var references = reference == null ? string.Empty : $"  <ItemGroup>\n    <ProjectReference Include=\"..\\{reference}\\{reference}.csproj\" />\n  </ItemGroup>\n";

        return $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFrameworks>{frameworks}</TargetFrameworks>\n    <Nullable>enable</Nullable>\n    <ImplicitUsings>enable</ImplicitUsings>\n  </PropertyGroup>\n{references}</Project>\n";
    }

    /// <summary>
    /// Whether the .NET installation this test runs on holds the reference assemblies for the framework: a review builds
    /// with no network, so a project can only target a framework whose pack is already there.
    /// </summary>
    private static bool HasReferencePackOf(string versionPrefix)
    {
        var dotnetRoot = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
        var packs = Path.Combine(dotnetRoot, "packs", "Microsoft.NETCore.App.Ref");

        if(!Directory.Exists(packs))
            return false;

        foreach(var folder in Directory.EnumerateDirectories(packs))
        {
            if(Path.GetFileName(folder).StartsWith(versionPrefix, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}