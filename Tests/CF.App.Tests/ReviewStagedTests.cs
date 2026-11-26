using Avalonia.Headless.XUnit;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// Review of the staged changes, and the way from a finding's code to the file on disk. The review is the test's; the file on disk is a
/// real one in a temporary folder.
/// </summary>
public sealed class ReviewStagedTests
{
    private const string _commit = "4f2a91c";

    [AvaloniaFact]
    public async Task StagedChangesAreReviewedAndNothingStagedHasNothingToRun()
    {
        using var host = new ReviewHost();
        host.Review.StagedNow = _ => StagedAnswer.Of(["src/a.cs", "src/b.cs"], 1, true, _commit, "tree-1", "base-1");
        host.Review.Result = _ => Samples.Result(ReviewOutcome.Blocked, [Samples.Finding("src/a.cs", 3, "TEAM001", Severity.Block), Samples.Finding("src/b.cs", 4, "TEAM002", Severity.Warn)], [Samples.Reviewed("src/a.cs"), Samples.Reviewed("src/b.cs")], null, "tree-1", "base-1");
        var model = host.Model;

        // the first segment is the push, the second the staged changes; choosing one starts nothing
        Assert.Equal(["The push", "Staged changes", "A folder"], model.Choices.Select(choice => choice.Label));
        model.SelectedChoice = model.Choices[1];
        await model.RefreshAsync();
        Assert.Equal(VerdictKind.StagedReady, model.Verdict.Kind);
        Assert.Equal("2 files staged", model.Verdict.Heading);
        Assert.Empty(host.Review.Scopes);

        await host.RunAsync();
        Assert.Equal(ScopeKind.Staged, Assert.Single(host.Review.Scopes).Kind);
        Assert.Equal(VerdictKind.StagedFindings, model.Verdict.Kind);
        Assert.Equal("in staged changes", model.Verdict.HeadingTail);
        Assert.Equal(["1 would block a push", "1 would only warn"], model.Verdict.Counts.Select(count => count.Text));
        Assert.Equal(["What the next commit would record", "2 files"], model.Verdict.Facts.Take(2).Select(fact => fact.Text));
        Assert.True(model.Verdict.LeavesOutUncommitted);
        Assert.Equal("Unstaged changes are not part of this review.", model.Verdict.LeavesOutText);
        Assert.Equal("2 staged, 2 with findings", model.PanelHead);
        var blocking = model.FileGroups.SelectMany(group => group.Findings).First(finding => finding.IsBlock);
        Assert.Equal("Would block", blocking.EffectWord);
        blocking.IsOpen = true;
        Assert.EndsWith(", where it blocks a push. Once committed, it would stop the push.", blocking.SourceLine, StringComparison.Ordinal);

        // the index moves on after the review: the run button asks for a new one, also when the same files are staged again
        Assert.True(model.ResultMatches);
        host.Review.StagedNow = _ => StagedAnswer.Of(["src/a.cs", "src/b.cs"], 1, true, _commit, "tree-1", "base-1");
        await model.RefreshAsync();
        Assert.False(model.StagedChanged);
        host.Review.StagedNow = _ => StagedAnswer.Of(["src/a.cs", "src/b.cs"], 1, true, _commit, "tree-2", "base-1");
        await model.RefreshAsync();
        Assert.True(model.StagedChanged);
        Assert.Equal("Review now", model.RunText);

        // nothing is staged: no button to run, and a fact about what is not staged
        using var empty = new ReviewHost();
        empty.Review.StagedNow = _ => StagedAnswer.Of([], 5, false, _commit);
        model = empty.Model;
        model.SelectedChoice = model.Choices[1];
        await model.RefreshAsync();

        Assert.Equal(VerdictKind.NothingStaged, model.Verdict.Kind);
        Assert.Equal("Nothing is staged", model.Verdict.Heading);
        Assert.Equal("git add", model.Verdict.LeadCode);
        Assert.Equal("5 files have changes that are not staged.", model.Verdict.ContentLine);
        Assert.False(model.ShowsBarRun);
        Assert.False(model.RunCommand.CanExecute(null));

        empty.Review.StagedNow = _ => StagedAnswer.Of([], 0, false, _commit);
        model.SelectedChoice = model.Choices[0];
        model.SelectedChoice = model.Choices[1];
        await model.RefreshAsync();
        Assert.Equal("No file has changed since the last commit.", model.Verdict.ContentLine);

        // a staged review that could not finish says so, also when it found something
        using var unfinished = new ReviewHost();
        unfinished.Review.Result = _ => Samples.Result(ReviewOutcome.Incomplete, [Samples.Finding("src/a.cs", 3, "TEAM001", Severity.Warn)], [Samples.Reviewed("src/a.cs")]);
        unfinished.Model.SelectedChoice = unfinished.Model.Choices[1];
        await unfinished.RunAsync();
        Assert.Equal(VerdictKind.Incomplete, unfinished.Model.Verdict.Kind);
    }

    [AvaloniaFact]
    public async Task FindingOpensItsFileInTheEditorInThreeStates()
    {
        using var host = new ReviewHost();
        var folder = Path.Combine(host.RepositoryPath, "src", "Billing");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "PaymentGateway.cs");
        var reviewed = "using System;\n\nclass PaymentGateway\n{\n    void Charge()\n    {\n        Send();\n    }\n}\n";
        File.WriteAllText(path, reviewed);
        var refs = PushedRefs.FromRefs([new PushedRef("refs/heads/main", _commit + new string('0', 33), "refs/heads/main", new string('0', 40))]);
        host.Review.PushScope = _ => PushScopeAnswer.Found(ReviewScope.ForPush("origin", "https://example.com/r.git", refs), "main", "origin");
        const string file = "src/Billing/PaymentGateway.cs";
        host.Review.Result = _ => Samples.Result(ReviewOutcome.Blocked, [Samples.Finding(file, 7, "TEAM001", Severity.Block)], [Samples.Reviewed(file)], new Dictionary<string, string> { [file] = reviewed });
        var model = host.Model;
        model.EditorName = "Visual Studio Code";
        var opened = new List<(string Path, int Line)>();
        model.OpenLineRequested += (target, line) => opened.Add((target, line));
        await host.RunAsync();
        var finding = Assert.Single(Assert.Single(model.FileGroups).Findings);

        // the same file: the head says which version the lines are, and the button opens the finding's own line
        finding.IsOpen = true;
        Assert.Equal("As pushed, in commit ", finding.HeadBefore);
        Assert.Equal(_commit, finding.HeadCode);
        Assert.False(finding.HasCopyNote);
        Assert.Equal("Open at line 7", finding.OpenSourceText);
        Assert.Equal("Open src/Billing/PaymentGateway.cs at line 7 in Visual Studio Code (Ctrl+O)", finding.OpenSourceTip);
        finding.OpenSourceCommand.Execute(null);
        Assert.Equal((path, 7), Assert.Single(opened));

        // the copy on disk has changed and the code is found again, further down
        File.WriteAllText(path, "// a new first line\n// and a second\n" + reviewed);
        finding.IsOpen = false;
        finding.IsOpen = true;
        Assert.Equal("Your copy on disk has changed since commit 4f2a91c. This code is now on line 9.", finding.CopyNote);
        Assert.Equal("Open at line 9", finding.OpenSourceText);

        // the code is not found: the file opens at its top, and the head says so
        File.WriteAllText(path, "class Other\n{\n}\n");
        finding.IsOpen = false;
        finding.IsOpen = true;
        Assert.Equal("The line could not be found in the file on disk; it opens at the top.", finding.CopyNote);
        Assert.Equal("Open the file", finding.OpenSourceText);
        Assert.True(finding.CanOpenSource);
        finding.OpenSourceCommand.Execute(null);
        Assert.Equal((path, 1), opened[^1]);

        // the file is gone: the button is disabled
        File.Delete(path);
        finding.IsOpen = false;
        finding.IsOpen = true;
        Assert.Equal("PaymentGateway.cs is no longer on disk.", finding.CopyNote);
        Assert.False(finding.OpenSourceCommand.CanExecute(null));

        // no editor that takes a line: the button says so, and opens the file
        model.EditorName = null;
        Assert.Equal("Open the file", finding.OpenSourceText);
        Assert.Equal("No editor that opens at a line was found.", finding.OpenSourceTip);
    }

    [AvaloniaFact]
    public async Task FindingReadsTheFileWhenItIsOpenedAndMovesOnlyToCodeThatIsThereOnce()
    {
        using var host = new ReviewHost();
        var folder = Path.Combine(host.RepositoryPath, "src");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "Gateway.cs");
        var reviewed = "class Gateway\n{\n    void Charge()\n    {\n        Send();\n    }\n}\n";
        File.WriteAllText(path, reviewed);
        var refs = PushedRefs.FromRefs([new PushedRef("refs/heads/main", _commit + new string('0', 33), "refs/heads/main", new string('0', 40))]);
        host.Review.PushScope = _ => PushScopeAnswer.Found(ReviewScope.ForPush("origin", "https://example.com/r.git", refs), "main", "origin");
        const string file = "src/Gateway.cs";
        host.Review.Result = _ => Samples.Result(ReviewOutcome.Blocked, [Samples.Finding(file, 5, "TEAM001", Severity.Block)], [Samples.Reviewed(file)], new Dictionary<string, string> { [file] = reviewed });
        var model = host.Model;
        model.EditorName = "Visual Studio Code";
        var opened = new List<(string Path, int Line)>();
        model.OpenLineRequested += (target, line) => opened.Add((target, line));
        await host.RunAsync();
        var finding = Assert.Single(Assert.Single(model.FileGroups).Findings);
        finding.IsOpen = true;

        // two lines are added above while the finding is open: the file is read again when the button is used
        File.WriteAllText(path, "// one\n// two\n" + reviewed);
        finding.OpenSourceCommand.Execute(null);
        Assert.Equal((path, 7), Assert.Single(opened));

        // the same three lines are in two methods: nothing says which one the finding was in, so the file opens at its top
        File.WriteAllText(path, "class Gateway\n{\n    void Charge()\n    {\n        Send();\n    }\n\n    void Refund()\n    {\n        Send();\n    }\n}\n");
        finding.OpenSourceCommand.Execute(null);
        Assert.Equal((path, 1), opened[^1]);
        Assert.Equal("The line could not be found in the file on disk; it opens at the top.", finding.CopyNote);
    }
}
