using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Setup;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// How Doctor checks the repository's pre-push, pre-commit, and lefthook setup and builds move previews.
/// </summary>
public sealed class DoctorHookTests
{
    private static string LateFoundMessage { get; } = "It runs on line 4 of .git/hooks/pre-push. Line 3, git lfs pre-push, reads the push's ref lines before it, so CommitFence gets none.";
    private static string FirstCommandHookScript { get; } = "printf '%s' example\n" + HookLine.PrePush;
    private static readonly SystemFileSystem _files = new SystemFileSystem();
    private static readonly int[] _expectedCurrentMarks = new int[] { 3, 4 };
    private static readonly int[] _expectedMovedLineNumbers = new int[] { 1, 2, 3, 4 };

    private static readonly HookLineCheckCase[] _hookLineCheckCases = new HookLineCheckCase[]
    {
        new HookLineCheckCase { Name = "hook line with spaced exit guard and trailing comment passes", Script = "#!/bin/sh\n" + HookLine.PrePushCommand + "\t||  exit\t$?  # stop push\n", Outcome = DoctorOutcome.Passes, Found = "Line 2 of .git/hooks/pre-push, ending in || exit $?, so it can stop a push.", Line = null },
        new HookLineCheckCase { Name = "standard hook line first after shebang passes", Script = HookScripts.FirstHookScript, Outcome = DoctorOutcome.Passes, Found = "Line 2 of .git/hooks/pre-push, ending in || exit $?, so it can stop a push.", Line = null },
        new HookLineCheckCase { Name = "hook after git lfs fails at line 4", Script = HookScripts.LateHookScript, Outcome = DoctorOutcome.Fails, Found = LateFoundMessage, Line = 4 },
        new HookLineCheckCase { Name = "hook after printf on line 1 fails at line 2", Script = FirstCommandHookScript, Outcome = DoctorOutcome.Fails, Found = "It runs on line 2 of .git/hooks/pre-push. Line 1, printf '%s' example, runs before it and may read the push's ref lines.", Line = 2 },
        new HookLineCheckCase { Name = "hook after printf on line 2 fails at line 3", Script = "#!/bin/sh\nprintf '%s' example\n" + HookLine.PrePush, Outcome = DoctorOutcome.Fails, Found = "It runs on line 3 of .git/hooks/pre-push. Line 2, printf '%s' example, runs before it and may read the push's ref lines.", Line = 3 },
        new HookLineCheckCase { Name = "commented hook line is not counted", Script = "#!/bin/sh\n# " + HookLine.PrePush + "\nexit 0\n", Outcome = DoctorOutcome.Fails, Found = "No line of .git/hooks/pre-push runs CommitFence.", Line = null },
        new HookLineCheckCase { Name = "hook without exit guard before exit 0 fails", Script = HookScripts.NoStopHookScript, Outcome = DoctorOutcome.Fails, Found = "Line 2 does not end in || exit $?, so it does not explicitly stop a push when CommitFence fails.", Line = 2 },
        new HookLineCheckCase { Name = "hook with or true fails", Script = "#!/bin/sh\n" + HookLine.PrePushCommand + " || true\n", Outcome = DoctorOutcome.Fails, Found = "Line 2 does not end in || exit $?, so it does not explicitly stop a push when CommitFence fails.", Line = 2 },
        new HookLineCheckCase { Name = "missing pre-push hook fails", Script = null, Outcome = DoctorOutcome.Fails, Found = "The repository has no pre-push hook.", Line = null },
        new HookLineCheckCase { Name = "comments and blank lines before hook line still pass", Script = "#!/bin/sh\n# hook comment\n\n  # another comment\n" + HookLine.PrePush, Outcome = DoctorOutcome.Passes, Found = "Line 5 of .git/hooks/pre-push, ending in || exit $?, so it can stop a push.", Line = null }
    };

    private static readonly LefthookFormCase[] _lefthookFormCases = new LefthookFormCase[]
    {
        new LefthookFormCase { Name = "commands mapping with four spaces", Form = "commands", OtherEntry = "    test:\n      run: echo test", Indent = "    ", EntryName = "commitfence:", Parallel = false },
        new LefthookFormCase { Name = "jobs list with four spaces", Form = "jobs", OtherEntry = "    - run: echo test", Indent = "    ", EntryName = "- name: commitfence", Parallel = false },
        new LefthookFormCase { Name = "parallel jobs list with two spaces", Form = "jobs", OtherEntry = "  - run: echo test", Indent = "  ", EntryName = "- name: commitfence", Parallel = true }
    };

    private static readonly HookMovePreviewCase[] _hookMovePreviewCases = new HookMovePreviewCase[]
    {
        new HookMovePreviewCase { Name = "local check script allows move preview", Script = HookScripts.LateShellHookScript, Earlier = "./check", CanMove = true },
        new HookMovePreviewCase { Name = "git lfs pre-push blocks move preview", Script = HookScripts.LateHookScript, Earlier = "git lfs pre-push", CanMove = false }
    };

    /// <summary>
    /// The hook line check case names evaluated by <see cref="ChecksTheHookLineAndExplainsWhereItIs"/>.
    /// </summary>
    public static TheoryData<string> HookLineCheckCaseNames { get; } = NamedCases.Names(_hookLineCheckCases);

    /// <summary>
    /// The lefthook form case names evaluated by <see cref="OffersAndRecognisesTheExistingLefthookForm"/>.
    /// </summary>
    public static TheoryData<string> LefthookFormCaseNames { get; } = NamedCases.Names(_lefthookFormCases);

    /// <summary>
    /// The hook move preview case names evaluated by <see cref="PreviewsMovingTheFourthLineOnlyWhenTheHookDoesNotRunGitLfs"/>.
    /// </summary>
    public static TheoryData<string> HookMovePreviewCaseNames { get; } = NamedCases.Names(_hookMovePreviewCases);

    /// <summary>
    /// The pre-push hook check verifies hook presence, ordering, exit handling, and move hints.
    /// </summary>
    /// <param name="caseName">The name of the hook line check case to run.</param>
    [Theory]
    [MemberData(nameof(HookLineCheckCaseNames))]
    public void ChecksTheHookLineAndExplainsWhereItIs(string caseName)
    {
        var testCase = NamedCases.Find(_hookLineCheckCases, caseName);

        using(var folder = new TestFolder())
        {
            var git = new DoctorGitStub(folder.Path);
            var check = new PrePushDoctorCheck(git, _files);

            if(testCase.Script != null)
                DoctorFixtures.Write(git.FindHook(git.Repository, "pre-push"), testCase.Script);

            var result = check.Run(DoctorFixtures.Context(git.Repository));

            Assert.Equal(testCase.Outcome, result.Outcome);
            Assert.Equal(testCase.Found, result.Found.ToString());
            Assert.Equal(testCase.Line, DoctorFixtures.ExcerptLineOf(result));

            if(testCase.Outcome == DoctorOutcome.Fails)
            {
                Assert.NotNull(result.Fix);
                Assert.True(DoctorFixtures.HasCopyTextAction(result.Fix.Actions, HookLine.PrePush));
            }
            else
            {
                Assert.Null(result.Fix);
            }

            if(string.CompareOrdinal(testCase.Script, FirstCommandHookScript) == 0)
            {
                Assert.StartsWith("Move the CommitFence line above line 1,", result.Fix.Text.ToString(), StringComparison.Ordinal);
                Assert.Null(result.Fix.AfterMove);
            }
        }
    }

    /// <summary>
    /// A pre-commit hook running CommitFence first passes the hook check with its pre-commit description.
    /// </summary>
    [Fact]
    public void RecognisesTheQuickReviewInPreCommit()
    {
        using(var folder = new TestFolder())
        {
            var git = new DoctorGitStub(folder.Path);

            DoctorFixtures.Write(git.FindHook(git.Repository, "pre-commit"), "#!/bin/sh\n" + HookLine.PreCommit + "\n");

            var result = new PrePushDoctorCheck(git, _files).Run(DoctorFixtures.Context(git.Repository));

            Assert.Equal(DoctorOutcome.Passes, result.Outcome);
            Assert.Equal("The pre-commit hook runs CommitFence first", result.Title);
            Assert.Contains("so it can stop a commit.", result.Found.ToString(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// When a lefthook wrapper calls lefthook without CommitFence, Doctor suggests the <c>lefthook.yml</c> entry and passes once merged.
    /// </summary>
    /// <param name="preCommit">Whether a <c>pre-commit</c> lefthook section already exists.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OffersTheLefthookEntryAndRecognisesItAfterAnEdit(bool preCommit)
    {
        using(var folder = new TestFolder())
        {
            var git = new DoctorGitStub(folder.Path);
            var wrapper = "#!/bin/sh\n# Generated by lefthook\ncall_lefthook run\n";

            DoctorFixtures.Write(git.FindHook(git.Repository, "pre-push"), wrapper);
            var config = Path.Combine(folder.Path, "lefthook.yml");
            var beforeCommit = "pre-commit:\n  commands:\n    commitfence:\n      run: '"
                + HookLine.PreCommit.Replace(" \"$@\"", "", StringComparison.Ordinal) + "'";

            if(preCommit)
            {
                DoctorFixtures.Write(git.FindHook(git.Repository, "pre-commit"), wrapper);
                DoctorFixtures.Write(config, beforeCommit);
            }

            var check = new PrePushDoctorCheck(git, _files);
            var result = check.Run(DoctorFixtures.Context(git.Repository));

            Assert.Equal("Doctor could not confirm that lefthook runs CommitFence before a push.", result.Found.ToString());

            var fix = Assert.IsType<DoctorFix>(result.Fix);
            var entry = DoctorFixtures.SingleActionOfKind(fix.Actions, DoctorActionKind.CopyText).Value;
            var beforePush = "pre-push:\n  commands:\n    commitfence:\n      run: '"
                + HookLine.PrePush.Replace("\"$@\"", "\"{1}\" \"{2}\"", StringComparison.Ordinal) + "'\n      use_stdin: true";

            Assert.Equal(beforePush, entry);
            Assert.DoesNotContain('+', entry);

            foreach(var character in entry)
            {
                Assert.True(char.IsAscii(character));
            }

            Assert.Equal("Entry to merge into lefthook.yml", fix.EntryHeading.ToString());
            Assert.StartsWith("If lefthook.yml already has pre-push: and commands:, paste only the commitfence: lines under commands:.",
                fix.EntryHint.ToString(), StringComparison.Ordinal);

            var open = SingleActionNotOfKind(fix.Actions, DoctorActionKind.CopyText);

            Assert.Equal(preCommit ? DoctorActionKind.OpenFile : DoctorActionKind.OpenFolder, open.Kind);
            Assert.Equal(preCommit ? "Open lefthook.yml" : "Open the repository folder", open.Label);
            Assert.Equal(preCommit ? config : folder.Path, open.Value);

            if(preCommit)
            {
                File.AppendAllText(config, "\n" + entry);
                SingleLineEqual(config, "pre-commit:");
            }
            else
            {
                DoctorFixtures.Write(config, entry);
            }

            Assert.Equal(DoctorOutcome.Passes, check.Run(DoctorFixtures.Context(git.Repository)).Outcome);
            DoctorFixtures.Write(config, entry.Replace("    commitfence:", "    test: {run: 'echo {use_stdin: true}'} # {use_stdin: true}\n    commitfence:", StringComparison.Ordinal));
            Assert.Equal(DoctorOutcome.Passes, check.Run(DoctorFixtures.Context(git.Repository)).Outcome);
        }
    }

    /// <summary>
    /// Doctor adapts its suggested <c>lefthook.yml</c> snippet to existing <c>commands</c> or <c>jobs</c> indentation and passes after pasting.
    /// </summary>
    /// <param name="caseName">The name of the lefthook form case to run.</param>
    [Theory]
    [MemberData(nameof(LefthookFormCaseNames))]
    public void OffersAndRecognisesTheExistingLefthookForm(string caseName)
    {
        var testCase = NamedCases.Find(_lefthookFormCases, caseName);

        using(var folder = new TestFolder())
        {
            var git = new DoctorGitStub(folder.Path);

            DoctorFixtures.Write(git.FindHook(git.Repository, "pre-push"), "#!/bin/sh\n# Generated by lefthook\ncall_lefthook run\n");
            var config = Path.Combine(folder.Path, "lefthook.yml");
            var settings = testCase.Parallel ? "  parallel: true\n" : "";
            var existing = $"pre-push:\n{settings}  {testCase.Form}:\n{testCase.OtherEntry}\n";

            DoctorFixtures.Write(config, existing);

            var check = new PrePushDoctorCheck(git, _files);
            var result = check.Run(DoctorFixtures.Context(git.Repository));

            Assert.Equal(DoctorOutcome.Fails, result.Outcome);

            var fix = Assert.IsType<DoctorFix>(result.Fix);
            var copy = DoctorFixtures.SingleActionOfKind(fix.Actions, DoctorActionKind.CopyText);
            var command = HookLine.PrePush.Replace("\"$@\"", "\"{1}\" \"{2}\"", StringComparison.Ordinal);
            var entry = $"{testCase.Indent}{testCase.EntryName}\n{testCase.Indent}  run: '{command}'\n{testCase.Indent}  use_stdin: true";
            var jobs = string.CompareOrdinal(testCase.Form, "jobs") == 0;

            Assert.Equal(jobs ? entry : $"pre-push:\n  commands:\n{entry}", copy.Value);
            Assert.Contains(jobs ? "Add this entry to the existing jobs: list of pre-push:"
                : "paste only the commitfence: lines under commands:", fix.EntryHint.ToString(), StringComparison.Ordinal);

            File.AppendAllText(config, jobs ? copy.Value : copy.Value.AsSpan().Slice("pre-push:\n  commands:\n".Length).ToString());
            result = check.Run(DoctorFixtures.Context(git.Repository));

            Assert.Equal(DoctorOutcome.Passes, result.Outcome);
            Assert.Equal("The pre-push hook runs CommitFence through lefthook", result.Title);
        }
    }

    /// <summary>
    /// Another lefthook command with <c>use_stdin</c> under <c>pre-push</c> or <c>pre-commit</c> causes Doctor to warn about stdin consumption.
    /// </summary>
    /// <param name="beforeEntry">An entry inserted before <c>commitfence:</c>.</param>
    /// <param name="afterEntry">An entry appended after the <c>pre-push:</c> section.</param>
    [Theory]
    [InlineData("    input:\n      run: cat\n      use_stdin: true\n", "")]
    [InlineData("    input: {run: cat, use_stdin: true}\n", "")]
    [InlineData("", "\npre-commit: {commands: {input: {run: cat, 'use_stdin': true}}}")]
    public void ExplainsWhenAnotherLefthookCommandMayReceiveThePushInput(string beforeEntry, string afterEntry)
    {
        using(var folder = new TestFolder())
        {
            var git = new DoctorGitStub(folder.Path);

            DoctorFixtures.Write(git.FindHook(git.Repository, "pre-push"), "#!/bin/sh\n# Generated by lefthook\ncall_lefthook run\n");
            var check = new PrePushDoctorCheck(git, _files);
            var fix = Assert.IsType<DoctorFix>(check.Run(DoctorFixtures.Context(git.Repository)).Fix);
            var entry = DoctorFixtures.SingleActionOfKind(fix.Actions, DoctorActionKind.CopyText).Value;
            var withInput = entry.Replace("    commitfence:", beforeEntry + "    commitfence:", StringComparison.Ordinal) + afterEntry;

            DoctorFixtures.Write(Path.Combine(folder.Path, "lefthook.yml"), withInput);

            var result = check.Run(DoctorFixtures.Context(git.Repository));

            Assert.Equal(DoctorOutcome.Fails, result.Outcome);
            Assert.Equal("Another command in lefthook.yml has use_stdin, so the push input may go to that command instead of CommitFence.", result.Found.ToString());
        }
    }

    /// <summary>
    /// Doctor previews moving CommitFence to line 2 when preceded by a local command, and omits the move when preceded by git lfs.
    /// </summary>
    /// <param name="caseName">The name of the hook move preview case to run.</param>
    [Theory]
    [MemberData(nameof(HookMovePreviewCaseNames))]
    public void PreviewsMovingTheFourthLineOnlyWhenTheHookDoesNotRunGitLfs(string caseName)
    {
        var testCase = NamedCases.Find(_hookMovePreviewCases, caseName);

        using(var folder = new TestFolder())
        {
            var git = new DoctorGitStub(folder.Path);
            var path = git.FindHook(git.Repository, "pre-push");

            DoctorFixtures.Write(path, testCase.Script);
            var result = new PrePushDoctorCheck(git, _files).Run(DoctorFixtures.Context(git.Repository));

            var now = Assert.IsType<DoctorExcerpt>(DoctorFixtures.ExcerptOf(result));

            Assert.Equal(_expectedCurrentMarks, DoctorFixtures.MarkedLineNumbers(now));

            if(testCase.CanMove)
            {
                var after = Assert.IsType<DoctorExcerpt>(DoctorFixtures.AfterMoveOf(result));

                Assert.Equal(_expectedMovedLineNumbers, LineNumbers(after));
                Assert.Equal(new string[] { "#!/bin/sh", HookLine.PrePush, "# Local checks", testCase.Earlier }, LineTexts(after));
                Assert.Equal(2, Assert.Single(DoctorFixtures.MarkedLineNumbers(after)));
            }
            else
            {
                Assert.Null(DoctorFixtures.AfterMoveOf(result));
                Assert.Contains("reads the same input", result.Fix.Text.ToString(), StringComparison.Ordinal);
            }

            Assert.Equal(testCase.Script, File.ReadAllText(path));
        }
    }

    private static DoctorAction SingleActionNotOfKind(IReadOnlyList<DoctorAction> actions, DoctorActionKind kind)
    {
        var matches = new List<DoctorAction>();

        foreach(var action in actions)
        {
            if(action.Kind != kind)
                matches.Add(action);
        }

        return Assert.Single(matches);
    }

    private static void SingleLineEqual(string path, string expected)
    {
        var matches = new List<string>();

        foreach(var line in File.ReadLines(path))
        {
            if(string.CompareOrdinal(line, expected) == 0)
                matches.Add(line);
        }

        Assert.Single(matches);
    }

    private static List<int> LineNumbers(DoctorExcerpt excerpt)
    {
        var numbers = new List<int>(excerpt.Lines.Count);

        foreach(var line in excerpt.Lines)
        {
            numbers.Add(line.Number);
        }

        return numbers;
    }

    private static List<string> LineTexts(DoctorExcerpt excerpt)
    {
        var texts = new List<string>(excerpt.Lines.Count);

        foreach(var line in excerpt.Lines)
        {
            texts.Add(line.Text);
        }

        return texts;
    }
}