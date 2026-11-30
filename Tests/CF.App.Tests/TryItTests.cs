using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using CF.App.Rules;
using CF.App.Rules.Page;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Rules;
using CF.Core.Code;
using CF.Core.Rules;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// Try it on the page of a rule: the code in the box and what the rule, as the page holds it now, says about it.
/// </summary>
public sealed class TryItTests
{
    private static readonly int[] _bracedIfLines = new int[] { 5, 6 };
    private static readonly string[] _trueAlone = new string[] { "true" };
    private static readonly string[] _braces = new string[] { "braces" };
    private static readonly string[] _oldAndNewText = new string[] { "old text", "new text" };

    private static string Snippet { get; } = """
        class C
        {
            void M(bool a)
            {
                if(a) { F(); }
                if(a) { F(); }
                if(a) F();
            }

            void F()
            {
            }
        }
        """;

    /// <summary>
    /// A rule that reads the name of the file is tried with a command on a file, and the box offers the command only while the rule
    /// is saved.
    /// </summary>
    [AvaloniaFact]
    public async Task ARuleTriedOnAFileOffersTheCommandOnlyOnceItIsSaved()
    {
        using(var host = new RulesHost(/*lang=json,strict*/ """{"rules":[{"id":"NAME","language":"csharp","for":"class","severity":"block","title":"Match the file name","require":{"isNamedLikeFile":true}}]}"""))
        {
            await host.Loaded;
            var page = host.Open("NAME");
            var tryIt = page.TryIt;

            // saved: the command, and where to run it
            Assert.True(tryIt.ReadsFileName);
            Assert.True(tryIt.ShowsCommand);
            Assert.Equal("commitfence rules try NAME <file>", tryIt.Command);
            Assert.Equal("This rule reads the name of the file, which pasted code does not have, so it is tried on a file instead. Run this in a terminal in `invoicing`, with the path of a file:", tryIt.CommandSentence);

            // unsaved changes: the command runs the saved rule, so the box says to save first
            page.Title += " now";
            Assert.False(tryIt.ShowsCommand);
            Assert.Equal("Save the rule to try it on a file.", tryIt.CommandSentence);
            page.SaveCommand.Execute(null);
            Assert.True(tryIt.ShowsCommand);

            // a new rule has nothing saved to run
            host.Model.NewRule();
            var draft = host.Model.CurrentPage;

            Assert.False(draft.TryIt.ShowsCommand);
        }
    }

    /// <summary>
    /// Try it judges the code by the rule as the page holds it, saved or not, each page keeps its own code, and the code is never
    /// written anywhere.
    /// </summary>
    [AvaloniaFact]
    public async Task PreviewUsesTheUnsavedRuleAndNeverPersistsCode()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM001");
            var tryIt = page.TryIt;
            var before = host.SettingsBytes();

            // the saved rule: two ifs have braces, which it forbids, and one has none
            await SetCodeAsync(tryIt, Snippet);

            Assert.Equal(TryPhase.Tried, tryIt.Phase);
            Assert.Equal(new BreaksAndFollows(2, 1), BreaksAndFollows.Of(tryIt));
            Assert.Equal(_bracedIfLines, StartLinesOf(VerdictsOf(tryIt.Verdicts, TryOutcome.BreaksIt)));

            // the same code against the rule with an edit that is not saved: the verdicts turn round, and the reason is in the page's words
            page.RequireFlow[0].SetValues(_trueAlone);
            await Signals.Idle(tryIt);
            Assert.True(page.IsDirty);
            Assert.Equal(new BreaksAndFollows(1, 2), BreaksAndFollows.Of(tryIt));
            var breaking = Assert.Single(VerdictsOf(tryIt.Verdicts, TryOutcome.BreaksIt));

            Assert.Equal(7, breaking.Span.StartLine);
            Assert.Contains("braces", tryIt.InPageWords(breaking.Reason), StringComparison.Ordinal);
            Assert.Equal(before, host.SettingsBytes());

            // a rule that is not saved yet
            host.Model.NewRule();
            var draft = host.Model.CurrentPage;

            draft.Title = "Ifs have braces";
            draft.OpenArtifactPicker(false);
            draft.ArtifactPicker.ChooseCommand.Execute(PickerEntries.FirstWithKey(draft.ArtifactPicker.Items, "if-statement"));
            draft.RequireFlow[0].SetProperty("braces");
            await SetCodeAsync(draft.TryIt, Snippet);
            Assert.Equal(TryPhase.Tried, draft.TryIt.Phase);
            Assert.Equal(new BreaksAndFollows(1, 2), BreaksAndFollows.Of(draft.TryIt));

            // each page keeps its own code while another is open
            host.Model.SelectedItem = host.Row("TEAM002");
            Assert.Equal(string.Empty, host.Model.CurrentPage.TryIt.Code);
            host.Model.SelectedItem = host.Row("TEAM001");
            Assert.Equal(Snippet, tryIt.Code);
            host.Model.NewRule();
            Assert.Equal(Snippet, host.Model.CurrentPage.TryIt.Code);

            // nothing of the code was written
            Assert.Equal(before, host.SettingsBytes());
            Assert.Equal(new string[] { host.SettingsPath }, Directory.GetFileSystemEntries(host.RepositoryPath));
        }
    }

    /// <summary>
    /// Each new answer replaces the verdicts of the one before, whatever it is: code that does not parse, no artifact, a rule that
    /// cannot be tried on sample code, a refusal, or an unfinished sentence.
    /// </summary>
    [AvaloniaFact]
    public async Task PreviewReplacesOldVerdictsWithTheCurrentOutcome()
    {
        var span = new SourceSpan(5, 1, 5, 20);
        var tried = TryAnswer.Of(new RuleTryResult
        {
            Status = TryStatus.Tried,
            Verdicts = new ArtifactVerdict[] { new ArtifactVerdict(TryOutcome.BreaksIt, span, "braces is true"), new ArtifactVerdict(TryOutcome.FollowsIt, span, string.Empty) },
            Reason = string.Empty
        });
        var answers = new Dictionary<string, TryAnswer>(StringComparer.Ordinal)
        {
            ["break 1"] = tried,
            ["break 2"] = tried,
            ["break 3"] = tried,
            ["break 4"] = tried,
            ["break 5"] = tried,
            ["break 6"] = tried,
            ["garbage"] = TryAnswer.Of(new RuleTryResult
            {
                Status = TryStatus.DoesNotParse,
                Verdicts = new List<ArtifactVerdict>(),
                Reason = "does not parse",
                Line = 3,
                Column = 1
            }),
            ["nothing"] = TryAnswer.Of(new RuleTryResult
            {
                Status = TryStatus.Tried,
                Verdicts = new List<ArtifactVerdict>(),
                Reason = string.Empty
            }),
            ["build"] = TryAnswer.Of(new RuleTryResult
            {
                Status = TryStatus.CannotBeTried,
                Verdicts = new List<ArtifactVerdict>(),
                Reason = "the rule judges the compiler's warnings, which CommitFence does not report"
            }),
            ["refused"] = TryAnswer.Refused("The property is not one of the artifact.")
        };
        var plan = new TryPlan("sentence", new TryAnswersByCode(answers).Answer);
        var tryIt = new TryItViewModel();

        tryIt.SentenceChanged("if statement", _braces, plan);

        await CheckAsync(tryIt, "break 1", TryPhase.Tried);
        await CheckAsync(tryIt, "garbage", TryPhase.DoesNotParse);

        Assert.Contains("line 3", tryIt.ParseText, StringComparison.Ordinal);
        await CheckAsync(tryIt, "break 2", TryPhase.Tried);
        await CheckAsync(tryIt, "nothing", TryPhase.NoArtifact);
        Assert.Contains("if statement", tryIt.Message, StringComparison.Ordinal);
        await CheckAsync(tryIt, "break 3", TryPhase.Tried);
        await CheckAsync(tryIt, "build", TryPhase.CannotBeTried);
        Assert.Equal("Cannot be tried on sample code: the rule judges the compiler's warnings, which CommitFence does not report.", tryIt.Message);
        await CheckAsync(tryIt, "break 4", TryPhase.Tried);
        await CheckAsync(tryIt, "refused", TryPhase.Refused);
        Assert.Contains("not one of the artifact", tryIt.Message, StringComparison.Ordinal);
        await CheckAsync(tryIt, "break 5", TryPhase.Tried);

        // the sentence is not finished: the old verdicts go, and a finished sentence brings the answer back
        tryIt.SentenceChanged("if statement", _braces, null);
        await Signals.Idle(tryIt);
        Assert.Equal(TryPhase.Unfinished, tryIt.Phase);
        Assert.Equal(new VerdictCounts(0, 0, 0), VerdictCounts.Of(tryIt));
        Assert.Empty(tryIt.Verdicts);
        tryIt.SentenceChanged("if statement", _braces, plan);
        await Signals.Idle(tryIt);
        Assert.Equal(TryPhase.Tried, tryIt.Phase);
        Assert.Equal(new VerdictCounts(1, 1, 0), VerdictCounts.Of(tryIt));
    }

    /// <summary>
    /// When the code changes while an older text is still being tried, only the answer for the latest text is shown.
    /// </summary>
    [AvaloniaFact]
    public async Task PreviewPublishesOnlyTheLatestText()
    {
        using(var gate = new ManualResetEventSlim())
        {
            using(var firstStarted = new ManualResetEventSlim())
            {
                var span = new SourceSpan(1, 1, 1, 2);
                var answer = new HeldOldTextAnswer(gate, firstStarted, span);
                var plan = new TryPlan("sentence", answer.Answer);
                var tryIt = new TryItViewModel();

                tryIt.SentenceChanged("if statement", new List<string>(), plan);
                var shown = new ShownCounts(tryIt);

                tryIt.Shown += shown.Record;

                tryIt.Code = "old text";
                await Task.Run(new SignalSetWait(firstStarted).Run, TestContext.Current.CancellationToken);
                tryIt.Code = "new text";
                gate.Set();
                await Signals.Idle(tryIt);

                Assert.Equal(_oldAndNewText, answer.Asked.ToArray());
                Assert.Equal(new BreaksAndFollows(0, 2), Assert.Single(shown.Seen));
                Assert.Equal(new BreaksAndFollows(0, 2), BreaksAndFollows.Of(tryIt));
            }
        }
    }

    /// <summary>
    /// Paste puts the text of the clipboard in the box in place of its code, and Clear empties the box and takes away the answer.
    /// </summary>
    [AvaloniaFact]
    public async Task PasteReplacesTheSnippetAndClearResetsThePreview()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM001");
            var view = new TryItView { DataContext = page.TryIt };

            using(var window = new ViewHost(view, 900, 700))
            {
                await SetCodeAsync(page.TryIt, "// code that is in the box before the paste");
                var clipboard = window.Window.Clipboard;

                if(clipboard == null)
                    throw new InvalidOperationException("the window has no clipboard");

                await clipboard.SetTextAsync(Snippet);

                view.PasteButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Signals.Until(page.TryIt, new TryItHoldsCode(page.TryIt, Snippet).IsMet);
                await Signals.Idle(page.TryIt);

                Assert.Equal(Snippet, view.Editor.Document.Text);
                Assert.Equal(TryPhase.Tried, page.TryIt.Phase);
                Assert.Equal(new BreaksAndFollows(2, 1), BreaksAndFollows.Of(page.TryIt));

                view.ClearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Signals.Idle(page.TryIt);

                Assert.Equal(string.Empty, view.Editor.Document.Text);
                Assert.Equal(string.Empty, page.TryIt.Code);
                Assert.Equal(new VerdictCounts(0, 0, 0), VerdictCounts.Of(page.TryIt));
                Assert.Empty(page.TryIt.Verdicts);
                Assert.Equal(TryPhase.Empty, page.TryIt.Phase);
            }
        }
    }

    private static async Task SetCodeAsync(TryItViewModel tryIt, string code)
    {
        var shown = Signals.Shown(tryIt);

        tryIt.Code = code;
        await shown;
        await Signals.Idle(tryIt);
    }

    private static async Task CheckAsync(TryItViewModel tryIt, string code, TryPhase phase)
    {
        await SetCodeAsync(tryIt, code);

        Assert.Equal(phase, tryIt.Phase);

        if(phase == TryPhase.Tried)
        {
            Assert.Equal(new VerdictCounts(1, 1, 0), VerdictCounts.Of(tryIt));
            Assert.Equal(2, tryIt.Verdicts.Count);
        }
        else
        {
            Assert.Equal(new VerdictCounts(0, 0, 0), VerdictCounts.Of(tryIt));
            Assert.Empty(tryIt.Verdicts);
        }
    }

    private static List<ArtifactVerdict> VerdictsOf(IReadOnlyList<ArtifactVerdict> verdicts, TryOutcome outcome)
    {
        var matches = new List<ArtifactVerdict>();

        foreach(var verdict in verdicts)
        {
            if(verdict.Outcome == outcome)
                matches.Add(verdict);
        }

        return matches;
    }

    private static List<int> StartLinesOf(List<ArtifactVerdict> verdicts)
    {
        var lines = new List<int>();

        foreach(var verdict in verdicts)
        {
            lines.Add(verdict.Span.StartLine);
        }

        return lines;
    }
}