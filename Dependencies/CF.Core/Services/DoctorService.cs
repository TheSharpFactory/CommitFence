using System;
using System.Collections.Generic;
using CF.Core.Ports;
using CF.Core.Setup;
using static CF.Core.Setup.DoctorTextPart;

namespace CF.Core.Services;

/// <summary>Runs the checks in the order of a push, keeping each diagnosis independent.</summary>
public sealed class DoctorService : IDoctorService
{
    private readonly IClock _clock;
    private readonly IProductInfoService _product;
    private readonly IDoctorGit _git;
    private readonly IDoctorMachine _machine;
    private readonly IDataFolder _dataFolder;
    private readonly List<IDoctorCheck> _checks;

    /// <summary>Creates the diagnosis with the installed languages' checks.</summary>
    /// <param name="parts">The clock, the machine, Git, the stores and the installed languages the checks read.</param>
    public DoctorService(DoctorServiceParts parts)
    {
        _clock = parts.Clock;
        _product = parts.Product;
        _git = parts.Git;
        _machine = parts.Machine;
        _dataFolder = parts.DataFolder;
        _checks = BuildChecks(parts);
    }

    private static List<IDoctorCheck> BuildChecks(DoctorServiceParts parts)
    {
        var git = parts.Git;
        var files = parts.Files;
        var checks = new List<IDoctorCheck>
        {
            new PrePushDoctorCheck(git, files),
            new HookProgramDoctorCheck(git, files, parts.Settings),
            new PathDoctorCheck(git)
        };

        foreach(var language in parts.Languages)
        {
            checks.AddRange(language.DoctorChecks);
        }

        checks.Add(new PrivateCopyDoctorCheck(parts.Snapshots));
        checks.Add(new EditorConfigDoctorCheck(files));

        return checks;
    }

    /// <inheritdoc />
    public DoctorReport Check(string folder, IProgress<int> started = null)
    {
        var startTime = _clock.Now;
        var parsed = ProductVersion.TryParseOwn(_product.Version);
        var version = parsed == null ? _product.Version : parsed.ToString();
        var program = _machine.ProgramPath;
        var checks = Run(new DoctorRunRequest(folder, program, version, started), out var gitVersion);
        var machine = new DoctorMachineFacts
        {
            ProgramPath = program,
            ProgramVersion = version,
            GitVersion = gitVersion,
            SdkVersion = FirstSdkVersion(checks),
            DataFolder = ReadDataFolder()
        };
        var checkedAt = _clock.Now;
        var failed = FailedChecks(checks);
        var beforeCommit = ReviewsBeforeCommit(checks);
        var ready = AllPass(checks);

        var heading = Heading(failed.Count, ready, beforeCommit);

        return new DoctorReport
        {
            Checks = checks,
            Machine = machine,
            CheckedAt = checkedAt,
            Duration = checkedAt >= startTime ? checkedAt - startTime : TimeSpan.Zero,
            Heading = heading,
            Verdict = Verdict(failed, ready, beforeCommit)
        };
    }

    private static List<DoctorCheckResult> FailedChecks(List<DoctorCheckResult> checks)
    {
        var failed = new List<DoctorCheckResult>();

        foreach(var check in checks)
        {
            if(check.Outcome == DoctorOutcome.Fails)
                failed.Add(check);
        }

        return failed;
    }

    private static bool ReviewsBeforeCommit(List<DoctorCheckResult> checks)
    {
        foreach(var check in checks)
        {
            if(string.CompareOrdinal(check.Title, PrePushDoctorCheck.PreCommitTitle) == 0)
                return true;
        }

        return false;
    }

    private static string Heading(int failed, bool ready, bool beforeCommit)
    {
        if(failed == 0)
        {
            if(!ready)
                return "Checks could not finish";

            return beforeCommit ? "Ready for commits" : "Ready for pushes";
        }

        return failed == 1 ? "1 check fails" : $"{failed} checks fail";
    }

    private string ReadDataFolder()
    {
        try
        {
            return _dataFolder.RootFolder;
        }
        catch(Exception exception) when(DoctorCheck.IsMachineFailure(exception))
        {
            // The private copy check reports the cause; the machine panel can only leave the path unknown.
            return null;
        }
    }

    private List<DoctorCheckResult> Run(DoctorRunRequest request, out string gitVersion)
    {
        gitVersion = null;
        var repository = (RepositoryLocation)null;

        try
        {
            gitVersion = _git.ReadVersion();
            if(gitVersion == null)
            {
                return CannotStart(new DoctorText(CodeText("git"), " was not found on the ", CodeText("PATH"), "."),
                    new DoctorText("Install Git or add it to the ", CodeText("PATH"), ", then check again."), true);
            }

            repository = _git.FindRepository(request.Folder);
            if(repository == null)
            {
                return CannotStart(new DoctorText(CodeText(request.Folder), " is not in a Git repository."),
                    new DoctorText("Run Doctor from a folder inside the repository."), false);
            }
        }
        catch(Exception exception) when(DoctorCheck.IsMachineFailure(exception))
        {
            return CannotStart(new DoctorText("Git could not locate the repository: ", DoctorCheck.Message(exception)),
                new DoctorText("Correct the Git problem shown above, then check again."), gitVersion == null);
        }

        var context = new DoctorContext(repository)
        {
            ProgramPath = request.ProgramPath,
            ProgramVersion = request.ProgramVersion,
            Machine = _machine,
            Git = _git
        };
        var results = new List<DoctorCheckResult>();

        var started = request.Started;

        if(started != null)
            started.Report(1);

        foreach(var check in _checks)
        {
            results.Add(check.Run(context));
            if(started != null)
                started.Report(results.Count + 1);
        }

        return results;
    }

    private List<DoctorCheckResult> CannotStart(DoctorText found, DoctorText fix, bool needsGit)
    {
        var first = _checks[0];
        var results = new List<DoctorCheckResult>
        {
            new DoctorCheckResult(first.Group, first.Title)
            {
                Outcome = DoctorOutcome.Fails,
                Found = found,
                Fix = new DoctorFix(fix, Array.Empty<DoctorAction>())
            }
        };

        for(var i = 1; i < _checks.Count; i++)
        {
            var check = _checks[i];
            var reason = needsGit ? new DoctorText("Not checked: it needs ", CodeText("git"), " to ", check.NeedsGit, ".")
                : new DoctorText("Not checked: it needs a Git repository.");

            results.Add(new DoctorCheckResult(check.Group, check.Title) { Outcome = DoctorOutcome.NotChecked, Found = reason });
        }

        return results;
    }

    private static DoctorText Verdict(List<DoctorCheckResult> failed, bool ready, bool beforeCommit)
    {
        if(beforeCommit)
        {
            return ready ? new DoctorText("Every check passes. Staged changes are reviewed before they are committed.")
                : new DoctorText("Check the results below to see whether this machine can review staged changes before a commit.");
        }

        if(failed.Count == 0)
        {
            return ready ? new DoctorText("Every check passes. A push from this machine is reviewed before it leaves.")
                : new DoctorText("Some checks did not run. Whether a push will be reviewed is unknown.");
        }

        var impact = failed[0].Impact;

        foreach(var check in failed)
        {
            if(check.Impact.CompareTo(impact) > 0)
                impact = check.Impact;
        }

        switch(impact)
        {
            case DoctorImpact.NoReview:
                return new DoctorText("Until it is fixed, pushes from this machine are not reviewed.");
            case DoctorImpact.HookDoesNotStopPush:
                return new DoctorText("Until it is fixed, a review that refuses a push may not stop it.");
            case DoctorImpact.HookOrder:
                return new DoctorText("Until it is fixed, a push that sends a commit ends as Review incomplete and is refused.");
            case DoctorImpact.HookOrderUncertain:
                return new DoctorText("Until it is fixed, a push that sends a commit can end as Review incomplete and be refused.");
            case DoctorImpact.Program:
                return new DoctorText("Until it is fixed, a push ends as Review incomplete and is refused.");
            case DoctorImpact.Sdk:
                return new DoctorText("Until it is fixed, a full review cannot build the push, so the push ends as Review incomplete and is refused.");
            case DoctorImpact.Review:
                return new DoctorText("A review may not finish until it is fixed.");
            default:
                throw new ArgumentOutOfRangeException(nameof(failed));
        }
    }

    private static string FirstSdkVersion(List<DoctorCheckResult> checks)
    {
        foreach(var check in checks)
        {
            if(check.SdkVersion != null)
                return check.SdkVersion;
        }

        return null;
    }

    private static bool AllPass(List<DoctorCheckResult> checks)
    {
        foreach(var check in checks)
        {
            if(check.Outcome != DoctorOutcome.Passes)
                return false;
        }

        return true;
    }
}