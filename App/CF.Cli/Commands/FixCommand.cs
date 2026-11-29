using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>Previews or applies a fix within the selected review scope.</summary>
internal sealed class FixCommand
{
    private readonly IReviewService _review;
    private readonly IFixService _fixes;
    private readonly CommandEnvironment _environment;

    public FixCommand(IReviewService review, IFixService fixes, CommandEnvironment environment)
    {
        _review = review;
        _fixes = fixes;
        _environment = environment;
    }

    public ExitCode Run(string[] args)
    {
        if(args.Length < 3 || IsNotAName(args[1]) || IsNotAName(args[2]))
            return BadUsage("fix needs a rule and a file.");

        var options = args.Skip(3).ToList();
        var apply = options.Remove("--apply");

        if(options.Contains("--apply") || options.Contains("--format") || options.Contains("--hook") || options.Contains("--files"))
            return BadUsage("fix accepts --apply once and reviews a push, the staged changes, a range or a folder.");

        if(!NamesAScope(options))
            options.Add("--push");

        var reviewArguments = new List<string> { "review" };

        reviewArguments.AddRange(options);

        var parsed = ReviewArguments.Parse(reviewArguments.ToArray(), allowPushHead: true);

        if(parsed.Arguments == null)
            return BadUsage(parsed.Error);

        try
        {
            return RunFix(args[1], Path.GetFullPath(args[2], _environment.CurrentFolder), parsed.Arguments, apply);
        }
        catch(Exception exception) when(exception is SettingsException || exception is ReviewTargetException || exception is ArgumentException)
        {
            return BadUsage(exception.Message);
        }
    }

    private static bool IsNotAName(string value)
    {
        return string.IsNullOrWhiteSpace(value) || value.StartsWith("--", StringComparison.Ordinal);
    }

    private static bool NamesAScope(List<string> options)
    {
        foreach(var option in options)
        {
            if(option == "--push" || option == "--staged" || option == "--base" || option == "--all")
                return true;
        }

        return false;
    }

    private ExitCode RunFix(string rule, string path, ReviewArguments arguments, bool apply)
    {
        var push = arguments.Mode == ReviewMode.Push ? _review.FindPushScope(_environment.CurrentFolder) : null;
        var scope = ScopeOf(arguments, push);

        if(arguments.Mode == ReviewMode.Push && arguments.HeadRevision != string.Empty && arguments.HeadRevision != "HEAD")
        {
            scope = scope == null ? null : SelectHead(scope, arguments.HeadRevision);
            if(scope == null)
            {
                push = _review.FindPushScope(_environment.CurrentFolder, arguments.HeadRevision);
                scope = push.Scope;
            }
        }

        if(scope == null)
            return NoFix(push == null ? null : push.Reason);

        var settings = arguments.SettingsPath == null ? null : Path.GetFullPath(arguments.SettingsPath, _environment.CurrentFolder);
        var result = _review.ReviewChanges(_environment.CurrentFolder, scope.WithoutHistory(), settings);

        if(result.Repository == null)
            return NoFix(FirstFailureReason(result));

        var file = Path.GetRelativePath(result.Repository.WorkFolder, path).Replace('\\', '/');
        var candidates = FindCandidates(result, rule, file);

        if(candidates.Count == 0)
            return NoFix();

        if(!AreAllInOneTree(candidates))
            return NoFix("The finding occurs in more than one reviewed tree. Choose a pushed ref with --head, or a range with --base and --head.");

        var answer = _fixes.SuggestFix(new FixRequest(result.Repository, candidates[0].Tree, candidates[0].Finding));

        if(answer.Fix == null)
            return NoFix(answer.Reason);

        if(!apply)
        {
            if(answer.Fix.Patch.Length > 0)
                _environment.Output.WriteLine(answer.Fix.DescribeReach(arguments.Mode == ReviewMode.All));

            if(answer.Fix.ByteChanges.Length > 0)
                _environment.Output.WriteLine(answer.Fix.ByteChanges);
            _environment.Output.Write(answer.Fix.Patch);
            return ExitCode.Passed;
        }

        var applied = _fixes.ApplyFix(answer.Fix);

        if(!applied.Succeeded)
        {
            _environment.Error.WriteLine(applied.Reason);
            return ExitCode.Blocked;
        }

        _environment.Output.WriteLine($"Applied the fix to {answer.Fix.File}. Review again before you push.");
        return ExitCode.Passed;
    }

    private static string FirstFailureReason(ReviewResult result)
    {
        foreach(var entry in result.Coverage)
        {
            if(entry.Status == CoverageStatus.Failed)
                return entry.Reason;
        }

        return null;
    }

    /// <summary>
    /// The findings of the rule in the file, each with every tree the review reported it in, in the order of the review.
    /// </summary>
    private static List<FixCandidate> FindCandidates(ReviewResult result, string rule, string file)
    {
        // Windows names a file in any letter case; other systems tell the cases apart.
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var candidates = new List<FixCandidate>();

        foreach(var finding in result.Findings)
        {
            if(finding.RuleId != rule || !string.Equals(finding.File, file, comparison))
                continue;

            foreach(var tree in result.TreesOf(finding))
            {
                candidates.Add(new FixCandidate(finding, tree));
            }
        }

        return candidates;
    }

    private static bool AreAllInOneTree(List<FixCandidate> candidates)
    {
        foreach(var candidate in candidates)
        {
            if(candidate.Tree != candidates[0].Tree)
                return false;
        }

        return true;
    }

    private static ReviewScope SelectHead(ReviewScope scope, string head)
    {
        var refs = new List<PushedRef>();

        foreach(var pushed in scope.PushedRefs.Refs)
        {
            if(!pushed.IsDeletion && (pushed.LocalRef == head || pushed.LocalRef == "refs/heads/" + head || pushed.LocalObject == head))
                refs.Add(pushed);
        }

        if(refs.Count == 0)
            return null;

        return ReviewScope.ForPush(scope.RemoteName, scope.RemoteUrl, PushedRefs.FromRefs(refs)).WithSource(scope.Source);
    }

    private ReviewScope ScopeOf(ReviewArguments arguments, PushScopeAnswer push)
    {
        switch(arguments.Mode)
        {
            case ReviewMode.Staged:
                return ReviewScope.ForStaged();
            case ReviewMode.Range:
                return ReviewScope.ForRange(arguments.BaseRevision, arguments.HeadRevision);
            case ReviewMode.All:
                return ReviewScope.ForWholeFolder(arguments.Target.Length == 0 ? string.Empty : Path.GetFullPath(arguments.Target, _environment.CurrentFolder));
            case ReviewMode.Push:
                return push == null ? null : push.Scope;
            case ReviewMode.Files:
            case ReviewMode.Hook:
                return null;
            default:
                throw new ArgumentOutOfRangeException(nameof(arguments));
        }
    }

    private ExitCode NoFix(string reason = null)
    {
        _environment.Error.WriteLine(new FixAnswer(Reason: reason).NoFixText);
        return ExitCode.Blocked;
    }

    private ExitCode BadUsage(string reason)
    {
        _environment.Error.WriteLine(reason);
        _environment.Error.WriteLine(UsageText.Text);
        return ExitCode.BadSettingsOrUsage;
    }
}