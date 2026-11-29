using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;
using static CF.Core.Setup.DoctorTextPart;

namespace CF.Core.Setup;

/// <summary>Reads the active hooks without executing them.</summary>
internal sealed class PrePushDoctorCheck : DoctorCheck
{
    private readonly IFileSystem _files;
    private readonly HookScript _hooks;

    public PrePushDoctorCheck(IDoctorGit git, IFileSystem files)
        : base("Git and the hook", "The pre-push hook runs CommitFence first", "find the hook")
    {
        _files = files;
        _hooks = new HookScript(git, files);
    }

    public static string PreCommitTitle { get; } = "The pre-commit hook runs CommitFence first";

    private static string Stop { get; } = "|| exit $?";

    protected override DoctorCheckResult Check(DoctorContext context)
    {
        var edit = _hooks.Inspect(context.Repository, HookKind.PrePush);

        if(edit.ReviewIndex < 0)
        {
            var remedy = CheckMissingReview(context, edit);

            if(remedy != null)
                return remedy;
        }

        if(!_files.FileExists(edit.GitPath))
            return NoHook(edit, new DoctorText("The repository has no pre-push hook."));

        if(!context.Machine.IsExecutable(edit.GitPath))
        {
            var name = Path.GetRelativePath(context.Repository.WorkFolder, edit.GitPath).Replace('\\', '/');

            return NoHook(edit, new DoctorText("Git cannot run ", CodeText(name), " because it is not executable."));
        }

        if(!_files.FileExists(edit.Path))
            return NoHook(edit, new DoctorText("The Husky wrapper has no team hook at ", CodeText(edit.ShownPath), "."));

        return ReadHook(edit) with { HookPath = edit.Path };
    }

    private DoctorCheckResult CheckMissingReview(DoctorContext context, HookEdit edit)
    {
        var managed = IsLefthook(edit) && CanRun(context, edit);
        var workFolder = context.Repository.WorkFolder;
        var path = Path.Combine(workFolder, LefthookAdvice.FileName);
        var configPath = managed && _files.FileExists(path) ? path : null;
        int? jobIndent = null;
        var lefthook = configPath == null ? null : CheckLefthook(workFolder, configPath, out jobIndent);

        if(lefthook != null)
            return lefthook;

        var beforeCommit = _hooks.Inspect(context.Repository, HookKind.PreCommit);

        if(beforeCommit.ReviewIndex >= 0 && CanRun(context, beforeCommit))
            return ReadHook(beforeCommit) with { Title = PreCommitTitle };

        if(!managed)
            return null;

        return new DoctorCheckResult(Group, Title)
        {
            Outcome = DoctorOutcome.Fails,
            Found = new DoctorText(LefthookAdvice.NotConfirmed),
            Fix = LefthookAdvice.Fix(edit.ShownPath, workFolder, configPath, jobIndent),
            Impact = DoctorImpact.NoReview
        };
    }

    private static bool IsLefthook(HookEdit edit)
    {
        return edit.ManualReason == null && edit.Manager == "lefthook";
    }

    private DoctorCheckResult CheckLefthook(string workFolder, string path, out int? jobIndent)
    {
        var config = _files.ReadAllText(path);
        var inspection = LefthookAdvice.Inspect(config);
        var hasEntry = inspection.HasEntry;
        var file = CodeText(LefthookAdvice.FileName);

        jobIndent = inspection.JobIndent;

        if(LefthookAdvice.HasOtherStdin(config, hasEntry))
        {
            var found = new DoctorText("Another command in ", file, " has ", CodeText("use_stdin"), ", so the push input may go to that command instead of CommitFence.");

            var fix = new DoctorText("Leave ", CodeText("use_stdin"), " only on CommitFence's pre-push entry.");
            var actions = new DoctorAction[] { new DoctorAction(DoctorActionKind.OpenFile, "Open lefthook.yml", path) };

            return Fail(found, new DoctorFix(fix, actions), DoctorImpact.HookOrderUncertain);
        }

        var canVerify = hasEntry && !LefthookAdvice.HasOverrides(config)
            && !_files.FileExists(Path.Combine(workFolder, "lefthook-local.yml")) && !_files.FileExists(Path.Combine(workFolder, "lefthook-local.yaml"));

        if(!canVerify)
            return null;

        var result = Pass(new DoctorText(file, " configures CommitFence for pre-push with standard input."));

        return result with { Title = "The pre-push hook runs CommitFence through lefthook" };
    }

    private bool CanRun(DoctorContext context, HookEdit edit)
    {
        return _files.FileExists(edit.GitPath) && context.Machine.IsExecutable(edit.GitPath);
    }

    private DoctorCheckResult NoHook(HookEdit edit, DoctorText found)
    {
        var path = _files.FileExists(edit.Path) ? edit.Path : null;
        var actions = path != null ? ScriptActions(edit, null) : new List<DoctorAction> { CopyLine(edit) };
        var fix = AdviceWithoutHook(edit);

        return Fail(found, new DoctorFix(fix, actions), DoctorImpact.NoReview) with { HookPath = path };
    }

    private static DoctorText AdviceWithoutHook(HookEdit edit)
    {
        if(edit.ManualReason != null)
            return ManualAdvice(edit);

        if(edit.Updated != null && edit.Original == null)
            return new DoctorText("Run ", CodeText("commitfence init --hook pre-push"), " to create ", CodeText(edit.ShownPath), " with the CommitFence line.");

        return new DoctorText("Put the CommitFence line first in an executable hook at ", CodeText(edit.ShownPath), ".");
    }

    private DoctorCheckResult ReadHook(HookEdit edit)
    {
        var shownPath = CodeText(edit.ShownPath);
        var review = edit.ReviewIndex;
        var verb = edit.Kind == HookKind.PrePush ? "push" : "commit";

        if(review < 0)
            return NoReviewLine(edit, shownPath);

        if(!edit.HasReviewLine)
        {
            return ScriptFailure(new ScriptFailureRequest
            {
                Edit = edit,
                Line = review + 1,
                Found = new DoctorText($"Line {review + 1} does not end in ", CodeText(Stop), $", so it does not explicitly stop a {verb} when CommitFence fails."),
                Fix = new DoctorText($"Replace the hook line with the line below so it can stop a {verb}. CommitFence does not change a hook script it did not write."),
                Impact = DoctorImpact.HookDoesNotStopPush
            });
        }

        var first = HookScript.FirstCommand(edit.Lines);

        if(review != first)
        {
            if(edit.Kind == HookKind.PreCommit)
            {
                return ScriptFailure(new ScriptFailureRequest
                {
                    Edit = edit,
                    Line = review + 1,
                    Found = new DoctorText($"It runs on line {review + 1} of ", shownPath, $". Line {first + 1} runs before it."),
                    Fix = new DoctorText("Move the CommitFence line so it is the first command."),
                    Impact = DoctorImpact.HookOrderUncertain
                });
            }

            return OutOfOrder(edit, shownPath, first, review);
        }

        return Pass(new DoctorText($"Line {review + 1} of ", shownPath, ", ending in ", CodeText(Stop), $", so it can stop a {verb}."));
    }

    private DoctorCheckResult NoReviewLine(HookEdit edit, DoctorTextPart shownPath)
    {
        var found = new DoctorText("No line of ", shownPath, " runs ", CodeText("CommitFence"), ".");

        if(edit.Updated != null)
        {
            var addition = DoctorExcerpt.HookInsert(edit);
            var script = edit.IsHusky ? "husky's" : "a plain shell hook";
            var fix = new DoctorText("Add the CommitFence line as the first command of ", shownPath,
                $". The script is {script}, so CommitFence can add it for you; nothing else in the script changes.");

            return new DoctorCheckResult(Group, Title)
            {
                Outcome = DoctorOutcome.Fails,
                Found = found,
                Fix = new DoctorFix(fix, ScriptActions(edit, null), addition.Before) { Addition = addition },
                Impact = DoctorImpact.NoReview
            };
        }

        return ScriptFailure(new ScriptFailureRequest
        {
            Edit = edit,
            Line = null,
            Found = found,
            Fix = AdviceWithoutReviewLine(edit),
            Impact = DoctorImpact.NoReview
        });
    }

    private static DoctorText AdviceWithoutReviewLine(HookEdit edit)
    {
        if(edit.ManualReason != null)
            return ManualAdvice(edit);

        if(edit.Manager == "pre-commit")
            return ManagedAdvice(edit, "pre-commit", ".pre-commit-config.yaml");

        if(edit.Manager == "overcommit")
            return ManagedAdvice(edit, "overcommit", ".overcommit.yml");

        return new DoctorText("Add the CommitFence line as the first command of the hook. CommitFence does not recognise this script, so it leaves it to you.");
    }

    private static DoctorText ManualAdvice(HookEdit edit)
    {
        var path = CodeText(edit.ShownPath);

        return edit.RunsGitLfs
            ? new DoctorText("To use the line below in ", path, ", arrange for both commands to get the hook input. ", edit.ManualReason)
            : new DoctorText("Add the CommitFence line as the first command of ", path, ". ", edit.ManualReason);
    }

    private static DoctorText ManagedAdvice(HookEdit edit, string manager, string config)
    {
        return new DoctorText($"Add the CommitFence line as the first command of the hook. {manager} writes ", CodeText(edit.ShownPath),
            " and would write over a line added there, so add it to ", CodeText(config), " instead.");
    }

    private DoctorCheckResult OutOfOrder(HookEdit edit, DoctorTextPart shownPath, int first, int review)
    {
        var prior = edit.Lines[first].Trim();
        var readsInput = prior == "git lfs pre-push" || prior == "git lfs pre-push \"$@\"";
        var consequence = readsInput
            ? ", reads the push's ref lines before it, so CommitFence gets none."
            : ", runs before it and may read the push's ref lines.";
        var found = new DoctorText($"It runs on line {review + 1} of ", shownPath, $". Line {first + 1}, ", CodeText(prior), consequence);
        var impact = readsInput ? DoctorImpact.HookOrder : DoctorImpact.HookOrderUncertain;

        if(edit.RunsGitLfs)
        {
            var current = DoctorExcerpt.Around(edit.Path, edit.Lines, review + 1, first + 1);

            return Fail(found, new DoctorFix(ManualAdvice(edit), ScriptActions(edit, current.Line), current), impact);
        }

        var move = first == 0 ? "Move the CommitFence line above line 1" : "Move the hook line up, under the first line";
        var fix = new DoctorText(move + ", so it reads the ref lines first. CommitFence does not change a hook script it did not write.");

        var excerpts = DoctorExcerpt.HookMove(edit.Path, edit.Lines, first + 1, review + 1);

        return Fail(found, new DoctorFix(fix, ScriptActions(edit, excerpts.Now.Line), excerpts.Now, excerpts.AfterMove), impact);
    }

    private DoctorCheckResult ScriptFailure(ScriptFailureRequest request)
    {
        var excerpt = DoctorExcerpt.Around(request.Edit.Path, request.Edit.Lines, request.Line);

        return Fail(request.Found, new DoctorFix(request.Fix, ScriptActions(request.Edit, request.Line), excerpt), request.Impact);
    }

    private static List<DoctorAction> ScriptActions(HookEdit edit, int? line)
    {
        return new List<DoctorAction> { new DoctorAction(DoctorActionKind.OpenFile, "Open the hook script", edit.Path, line), CopyLine(edit) };
    }

    private static DoctorAction CopyLine(HookEdit edit)
    {
        return new DoctorAction(DoctorActionKind.CopyText, "Copy the hook line", HookLine.For(edit.Kind));
    }
}