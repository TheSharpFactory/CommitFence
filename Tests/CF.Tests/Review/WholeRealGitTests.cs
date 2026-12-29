using System;
using System.Collections.Generic;
using CF.Core.Collections;
using CF.Core.Ports;
using CF.Core.Texts;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The whole-folder review on real git, and the push and the range review that must agree on code that does not compile, with
/// a breach and once it is fixed. These start git and the program.
/// </summary>
public sealed class WholeRealGitTests
{
    private static string ConsumerProject { get; } = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net11.0</TargetFramework>
          </PropertyGroup>
          <ItemGroup>
            <ProjectReference Include="..\Library\Library.csproj" />
          </ItemGroup>
        </Project>
        """;

    private static string OneBreachSummary { get; } = "1 of 1 files reviewed: 1 blocking, 0 warning.";

    private static string CleanSummary { get; } = "1 of 1 files reviewed: 0 blocking, 0 warning.";

    private static string CallToAdd { get; } = """
        public int Three()
        {
            return new Greeter().Add(1, 2);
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
    /// A renamed library file breaks a rule and loses a method that an untouched project still calls. The push hook and a range
    /// review of the same commits both stop on the one breach, at its line under the new path. With only the breach fixed both
    /// review the file and pass, though the project still does not compile: neither makes a build.
    /// </summary>
    [Fact]
    public void APushAndARangeReviewStopOnABreachAndPassOnceItIsFixedInCodeThatDoesNotCompile()
    {
        using(var sandbox = new GitSandbox())
        {
            sandbox.InstallProgram();
            var repository = sandbox.CreateRepository("acceptance");

            repository.Write("Library/Library.csproj", ReviewSources.ProjectFile + "\n");
            repository.Write("Library/Greeter.cs", ReviewSources.Class("Greeter", ReviewSources.Add, ReviewSources.Twice, ReviewSources.SignOk));
            repository.Write("Consumer/Consumer.csproj", ConsumerProject + "\n");
            repository.Write("Consumer/Use.cs", ReviewSources.Class("Use", CallToAdd));
            repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.Team010));
            repository.InstallTeamHook();
            repository.Commit("initial");
            repository.Git("push", "-q", "--no-verify", "origin", "main");

            // a clean push goes through the hook and the remote follows
            repository.Write("Library/Extra.cs", ReviewSources.Class("Extra", ReviewSources.SignOk));
            var cleanTip = repository.Commit("a clean change");
            var cleanPush = sandbox.RunGit(repository.Folder, "push", "origin", "main");

            Assert.True(cleanPush.ExitCode == 0, "the hook said: " + cleanPush.Output + cleanPush.Error);
            Assert.Equal("refs/heads/main " + cleanTip, repository.RemoteRefs());

            // the rename also puts braces around a single-line if and removes Add, which the consumer still calls
            var renamed = ReviewSources.Class("Greeter", ReviewSources.Twice, ReviewSources.SignBad);

            repository.Git("mv", "Library/Greeter.cs", "Library/Salutation.cs");
            repository.Write("Library/Salutation.cs", renamed);
            var badTip = repository.Commit("Greeter.cs is renamed, breaks the rule and loses Add");

            var push = sandbox.RunGit(repository.Folder, "push", "origin", "main");
            var range = sandbox.RunProgram(repository.Folder, "review", "--base", cleanTip, "--head", badTip);

            var hookText = push.Output + push.Error;
            var pushFinding = Assert.Single(FindingsIn(hookText));

            // the hook stops the push at the breach
            Assert.NotEqual(0, push.ExitCode);
            Assert.Equal("refs/heads/main " + cleanTip, repository.RemoteRefs());
            Assert.StartsWith($"Library/Salutation.cs({ReviewSources.LineOf(renamed, "if(x > 0)")},9): error TEAM010: ", pushFinding, StringComparison.Ordinal);

            // the range review of the same commits says the same
            Assert.Equal(1, range.ExitCode);
            Assert.Equal(pushFinding, Assert.Single(FindingsIn(range.Output)));

            // the summary also counts a finding that names no line, as a compiler's error can
            Assert.Contains(OneBreachSummary, hookText, StringComparison.Ordinal);
            Assert.Contains(OneBreachSummary, range.Output, StringComparison.Ordinal);

            // only the breach is fixed: Add is still gone and the consumer still calls it
            repository.Write("Library/Salutation.cs", ReviewSources.Class("Greeter", ReviewSources.Twice, ReviewSources.SignOk));
            var correctedTip = repository.Commit("the breach is fixed, Add is still missing");

            var correctedPush = sandbox.RunGit(repository.Folder, "push", "origin", "main");
            var correctedRange = sandbox.RunProgram(repository.Folder, "review", "--base", cleanTip, "--head", correctedTip);

            AssertOneFilePassed(correctedPush);
            AssertOneFilePassed(correctedRange);
            Assert.Equal("refs/heads/main " + correctedTip, repository.RemoteRefs());
        }
    }

    // a review that covered no file would pass as well, so the summary must count the one file
    private static void AssertOneFilePassed(ProcessResult review)
    {
        var text = review.Output + review.Error;

        Assert.True(review.ExitCode == 0, text);
        Assert.Contains(CleanSummary, text, StringComparison.Ordinal);
        Assert.Empty(FindingsIn(text));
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
}