using System;
using System.Collections.Generic;
using System.Globalization;
using CF.App.Rules.Page;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// What the verdict of the Review screen says: before a review, about the staged files before they are reviewed, and about the
/// result of a review of a push, of the staged changes, of a folder or of the unstaged changes, with the facts under it.
/// </summary>
internal sealed class ReviewVerdicts
{
    private static double SecondsWithDecimal { get; } = 10;
    private static string StagedNothingBlocks { get; } = "No blocking findings in the staged changes";
    private static int MostStagedFilesListed { get; } = 8;
    private static string NoFolderHeading { get; } = "No folder reviewed yet";
    private static string NoFolderLead { get; } = "It is read as the working folder holds it, old findings included.";
    private static string UnstagedNothingBlocks { get; } = "No blocking findings in unstaged changes";
    private static string NothingUnstagedHeading { get; } = "No unstaged changes to review";
    private static string NothingUnstagedLead { get; } = "Git found no unstaged source changes eligible for review. Deleted files and mode-only changes have no code to check; ignored files and files Git is told to skip (assume-unchanged, skip-worktree) are not looked at.";
    private static string UnstagedWorking { get; } = "Reading unstaged changes, then checking them.";
    private static string CouldNotFinish { get; } = "The review could not finish. Fix what is listed below, then review again.";

    private readonly IClock _clock;

    public ReviewVerdicts(IClock clock)
    {
        _clock = clock;
    }

    public static VerdictViewModel Starting()
    {
        return VerdictViewModel.Blank(VerdictKind.NoReview, "No review yet", "Run one to see what a push would meet.");
    }

    public static VerdictViewModel NoFolderYet()
    {
        return VerdictViewModel.Blank(VerdictKind.NoReview, NoFolderHeading, NoFolderLead);
    }

    /// <summary>
    /// A review of the unstaged changes while it runs: the turning tile, "Reviewing", one plain piece that says what it does, and in
    /// place of the facts the bar of a running review, whose size is not known. No fact: nothing is known yet.
    /// </summary>
    public static VerdictViewModel UnstagedRunning()
    {
        return new VerdictViewModel(new VerdictParts
        {
            Kind = VerdictKind.Running,
            Heading = "Reviewing",
            Lead = string.Empty,
            Counts = new List<CountPieceViewModel> { new CountPieceViewModel(UnstagedWorking, CountPieceKind.Plain) },
            Facts = new List<FactViewModel>()
        })
        {
            ShowsWorkingBar = true
        };
    }

    /// <summary>
    /// The unstaged changes before their first run: the scope as the title, the fact a result of theirs opens with, and a lead that
    /// says they are not reviewed yet. The head holds no button: Review now is in the bar, where it stays in every state of theirs.
    /// Nothing is read from git for it, so it names no file and no count.
    /// </summary>
    public static VerdictViewModel UnstagedBefore()
    {
        var facts = new List<FactViewModel>();

        facts.Add(new FactViewModel("unstaged", ReviewFactsRequest.WorkingCopyFact));
        return new VerdictViewModel(new VerdictParts
        {
            Kind = VerdictKind.UnstagedReady,
            Heading = ReviewStates.UnstagedBlankHeading,
            Lead = ReviewStates.UnstagedBlankLead,
            Counts = new List<CountPieceViewModel>(),
            Facts = facts
        })
        {
            LeadCode = ReviewStates.UnstagedBlankCode
        };
    }

    /// <summary>
    /// The moment, by the screen's clock, at which a review that has just come back is shown. For the unstaged changes, take it
    /// once, give it to <c>ReviewFindingRows.RememberReviewTime</c> before the rows of the result are built, and then to
    /// <see cref="DescribeUnstaged" />, so that the code of a finding and the time fact name the same minute.
    /// </summary>
    public DateTimeOffset ReviewedNow()
    {
        return _clock.Now;
    }

    public static VerdictViewModel NoPush(PushScopeAnswer answer)
    {
        return VerdictViewModel.Blank(VerdictKind.NoPush, "No push to review", answer.Reason);
    }

    public static VerdictViewModel StagedBlank(StagedAnswer answer)
    {
        if(answer.Reason.Length > 0)
        {
            return new VerdictViewModel(new VerdictParts
            {
                Kind = VerdictKind.StagedUnreadable,
                Heading = "Staged changes cannot be read",
                Lead = string.Empty,
                Counts = new List<CountPieceViewModel>(),
                Facts = new List<FactViewModel>()
            })
            {
                ShowsTryAgain = true,
                ProblemFirst = answer.Reason.TrimEnd().EndsWith('.') ? answer.Reason.TrimEnd() : answer.Reason.TrimEnd() + ".",
                ProblemRest = "Try again; if it fails again, Doctor checks git on this machine."
            };
        }

        var commitFact = answer.HasCommit ? new FactViewModel("commit", "On top of commit ", answer.HeadCommit) : new FactViewModel("commit", "For the first commit");

        if(answer.NothingStaged)
        {
            var none = answer.HasCommit ? "No file has changed since the last commit." : "No changes are staged for the first commit.";
            var content = answer.UnstagedCount == 0 ? none : answer.UnstagedCount == 1 ? "1 file changed, none staged" : $"{answer.UnstagedCount} files changed, none staged";
            var rows = UnstagedRows(answer);
            var more = answer.UnstagedCount - rows.Count;

            return new VerdictViewModel(new VerdictParts
            {
                Kind = VerdictKind.NothingStaged,
                Heading = "Nothing is staged",
                Lead = "Stage files with git add and they show here, to review before you commit.",
                Counts = new List<CountPieceViewModel>(),
                Facts = new List<FactViewModel> { new FactViewModel("commit", commitFact.Text, commitFact.Code), new FactViewModel("file", content) }
            })
            {
                LeadCode = "git add",
                ContentLine = content,
                FileRows = rows,
                FileListHeading = rows.Count > 0 ? $"{answer.UnstagedCount} changed, none staged" : string.Empty,
                MoreFiles = more > 0 ? $"and {more} more" : string.Empty
            };
        }

        var count = answer.Staged.Count;
        var sizes = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach(var size in answer.Sizes)
        {
            sizes.Add(size.Path, size.Lines);
        }

        var knowsLines = sizes.Count == count;
        var total = TotalLines(sizes);
        var files = count == 1 ? "1 file" : $"{count} files";
        var filesFact = knowsLines ? $"{files}, {total} {(total == 1 ? "line" : "lines")}" : files;
        var listed = new List<ListedFile>();
        var stagedFiles = new List<PathFileLine>();

        for(var i = 0; i < Math.Min(count, MostStagedFilesListed); i++)
        {
            var path = answer.Staged[i];
            var note = sizes.TryGetValue(path, out var lines) ? $"{lines} {(lines == 1 ? "line" : "lines")}" : string.Empty;

            listed.Add(new ListedFile(new PathFileLine(path), note));
            stagedFiles.Add(new PathFileLine(path));
        }

        return new VerdictViewModel(new VerdictParts
        {
            Kind = VerdictKind.StagedReady,
            Heading = count == 1 ? "1 file staged" : $"{count} files staged",
            Lead = "Not reviewed yet. Review them to see what the next commit would meet.",
            Counts = new List<CountPieceViewModel>(),
            Facts = new List<FactViewModel> { commitFact, new FactViewModel("file", filesFact) }
        })
        {
            StagedFiles = stagedFiles,
            FileRows = listed,
            FileListHeading = $"{count} staged, not reviewed",
            MoreFiles = count > MostStagedFilesListed ? $"and {count - MostStagedFilesListed} more" : string.Empty
        };
    }

    public VerdictViewModel Describe(ReviewResult result, int filesWithFindings)
    {
        var block = ReviewFindings.BlockingCount(result.Findings);
        var warn = result.Findings.Count - block;
        var counts = new List<CountPieceViewModel>();
        var facts = Facts(new ReviewFactsRequest { Result = result, FilesWithFindings = filesWithFindings });

        switch(result.Outcome)
        {
            case ReviewOutcome.Blocked:
                counts.Add(new CountPieceViewModel(block == 1 ? "1 finding blocks it" : $"{block} findings block it", CountPieceKind.Block));
                AddWarnings(counts, warn, "only warns", "only warn");
                return new VerdictViewModel(new VerdictParts
                {
                    Kind = VerdictKind.Refused,
                    Heading = "Push refused",
                    Lead = string.Empty,
                    Counts = counts,
                    Facts = facts
                });
            case ReviewOutcome.Warned:
                counts.Add(new CountPieceViewModel("Nothing blocks it", CountPieceKind.Allow));
                AddWarnings(counts, warn, "only warns", "only warn");
                return new VerdictViewModel(new VerdictParts
                {
                    Kind = VerdictKind.AllowedWithWarnings,
                    Heading = "Push allowed",
                    Lead = string.Empty,
                    Counts = counts,
                    Facts = facts
                });
            case ReviewOutcome.Clean:
                counts.Add(new CountPieceViewModel("No findings", CountPieceKind.Allow));
                return new VerdictViewModel(new VerdictParts
                {
                    Kind = VerdictKind.AllowedClean,
                    Heading = "Push allowed",
                    Lead = string.Empty,
                    Counts = counts,
                    Facts = facts
                });
            default:
                counts.Add(new CountPieceViewModel("The review could not finish, so the push was not allowed. Fix what is listed below, then review again.", CountPieceKind.Plain));
                return new VerdictViewModel(new VerdictParts
                {
                    Kind = VerdictKind.Incomplete,
                    Heading = "Review incomplete",
                    Lead = string.Empty,
                    Counts = counts,
                    Facts = facts
                });
        }
    }

    /// <summary>
    /// The verdict of a review of the staged changes: it counts what the next commit would meet and refuses nothing. The line under
    /// the facts says when a staged file also has changes that are not staged.
    /// </summary>
    public VerdictViewModel DescribeStaged(ReviewResult result, int filesShown, StagedAnswer staged, string headCommit)
    {
        var findings = result.Findings;
        var block = ReviewFindings.BlockingCount(findings);
        var warn = findings.Count - block;
        var facts = Facts(new ReviewFactsRequest
        {
            Result = result,
            FilesWithFindings = filesShown,
            Kind = ReviewKind.Staged,
            HeadCommit = headCommit
        });
        var unstaged = staged != null && staged.StagedFileHasUnstagedChanges;
        var unstagedLine = UnstagedLine(staged == null ? 0 : staged.UnstagedCount);
        var counts = new List<CountPieceViewModel>();

        if(result.Outcome == ReviewOutcome.Incomplete)
        {
            counts.Add(new CountPieceViewModel("The review could not finish. Fix what is listed below, then review again.", CountPieceKind.Plain));
            return new VerdictViewModel(new VerdictParts
            {
                Kind = VerdictKind.Incomplete,
                Heading = "Review incomplete",
                Lead = string.Empty,
                Counts = counts,
                Facts = facts
            })
            {
                LeavesOutUncommitted = unstaged,
                LeavesOutText = unstagedLine,
                LeavesOutQuiet = true
            };
        }

        if(findings.Count == 0)
        {
            counts.Add(new CountPieceViewModel("No findings", CountPieceKind.Allow));
            return new VerdictViewModel(new VerdictParts
            {
                Kind = VerdictKind.StagedClean,
                Heading = StagedNothingBlocks,
                Lead = string.Empty,
                Counts = counts,
                Facts = facts
            })
            {
                LeavesOutUncommitted = unstaged,
                LeavesOutText = unstagedLine,
                LeavesOutQuiet = true
            };
        }

        if(block > 0)
            counts.Add(new CountPieceViewModel(block == 1 ? "1 finding would block it" : $"{block} findings would block it", CountPieceKind.Block));

        if(block > 0)
        {
            AddWarnings(counts, warn, "would only warn", "would only warn");
        }
        else
        {
            counts.Add(new CountPieceViewModel($"{warn} {(warn == 1 ? "finding" : "findings")} would only warn", CountPieceKind.Warn));
        }

        var heading = block == 0 ? StagedNothingBlocks : block == 1 ? "1 blocking finding in the staged changes" : $"{block} blocking findings in the staged changes";

        return new VerdictViewModel(new VerdictParts
        {
            Kind = VerdictKind.StagedFindings,
            Heading = heading,
            Lead = string.Empty,
            Counts = counts,
            Facts = facts
        })
        {
            HasBlocking = block > 0,
            LeavesOutUncommitted = unstaged,
            LeavesOutText = unstagedLine,
            LeavesOutQuiet = true
        };
    }

    /// <summary>
    /// The verdict of a review of the unstaged changes, from the outcome the shared review decided: a blocking finding comes first,
    /// even when a file could not be checked; then a review that could not finish; then warnings; then no findings. A run that found
    /// no change with code to check says so, and can run again.
    /// </summary>
    /// <param name="result">What the review of the unstaged changes came back with.</param>
    /// <param name="reviewedAt">When the result came back, as <see cref="ReviewedNow" /> gave it.</param>
    public static VerdictViewModel DescribeUnstaged(ReviewResult result, DateTimeOffset reviewedAt)
    {
        if(FoundNothingUnstaged(result))
            return NothingUnstaged(result, reviewedAt);

        var findings = result.Findings;
        var block = ReviewFindings.BlockingCount(findings);
        var warn = findings.Count - block;
        var facts = Facts(new ReviewFactsRequest { Result = result, Kind = ReviewKind.Unstaged }, reviewedAt);
        var counts = new List<CountPieceViewModel>();

        switch(result.Outcome)
        {
            case ReviewOutcome.Blocked:
                return UnstagedBlocked(result, block, warn, facts);
            case ReviewOutcome.Warned:
                counts.Add(new CountPieceViewModel($"{warn} {(warn == 1 ? "finding" : "findings")} would only warn", CountPieceKind.Warn));
                return new VerdictViewModel(new VerdictParts
                {
                    Kind = VerdictKind.UnstagedFindings,
                    Heading = UnstagedNothingBlocks,
                    Lead = string.Empty,
                    Counts = counts,
                    Facts = facts
                });
            case ReviewOutcome.Clean:
                counts.Add(new CountPieceViewModel("No findings", CountPieceKind.Allow));
                return new VerdictViewModel(new VerdictParts
                {
                    Kind = VerdictKind.UnstagedClean,
                    Heading = UnstagedNothingBlocks,
                    Lead = string.Empty,
                    Counts = counts,
                    Facts = facts
                });
            default:
                counts.Add(new CountPieceViewModel(CouldNotFinish, CountPieceKind.Plain));
                return new VerdictViewModel(new VerdictParts
                {
                    Kind = VerdictKind.Incomplete,
                    Heading = "Review incomplete",
                    Lead = string.Empty,
                    Counts = counts,
                    Facts = facts
                });
        }
    }

    /// <summary>
    /// A blocking finding decides the verdict even when a file could not be checked: the heading stays the blocking one, and a piece
    /// beside the other counts, with the off glyph, says how many files the list of reasons names.
    /// </summary>
    private static VerdictViewModel UnstagedBlocked(ReviewResult result, int block, int warn, List<FactViewModel> facts)
    {
        var counts = new List<CountPieceViewModel>();
        var notChecked = FilesNotChecked(result);

        counts.Add(new CountPieceViewModel(block == 1 ? "1 blocking finding" : $"{block} blocking findings", CountPieceKind.Block));
        AddWarnings(counts, warn, "would only warn", "would only warn");
        if(notChecked > 0)
            counts.Add(new CountPieceViewModel(notChecked == 1 ? "1 file could not be checked" : $"{notChecked} files could not be checked", CountPieceKind.NotChecked));

        return new VerdictViewModel(new VerdictParts
        {
            Kind = VerdictKind.UnstagedFindings,
            Heading = block == 1 ? "1 blocking finding in unstaged changes" : $"{block} blocking findings in unstaged changes",
            Lead = string.Empty,
            Counts = counts,
            Facts = facts
        })
        {
            HasBlocking = true
        };
    }

    /// <summary>
    /// The run found no change on disk with code to check: a clean outcome with no file covered and nothing found or exempted.
    /// </summary>
    private static bool FoundNothingUnstaged(ReviewResult result)
    {
        if(result.Outcome != ReviewOutcome.Clean || result.Findings.Count > 0 || result.ExemptedFindings.Count > 0)
            return false;

        foreach(var entry in result.Coverage)
        {
            if(entry.Kind == CoverageKind.File)
                return false;
        }

        return true;
    }

    private static VerdictViewModel NothingUnstaged(ReviewResult result, DateTimeOffset reviewedAt)
    {
        var facts = new List<FactViewModel>();

        facts.Add(TimeFact(result, reviewedAt));
        return new VerdictViewModel(new VerdictParts
        {
            Kind = VerdictKind.NothingUnstaged,
            Heading = NothingUnstagedHeading,
            Lead = NothingUnstagedLead,
            Counts = new List<CountPieceViewModel>(),
            Facts = facts
        });
    }

    /// <summary>
    /// The files the review could not check. The failure of the review's scope names no file and is not counted.
    /// </summary>
    private static int FilesNotChecked(ReviewResult result)
    {
        var files = new HashSet<string>(StringComparer.Ordinal);

        foreach(var entry in result.Coverage)
        {
            if(ReviewFileRows.IsFileEntry(result, entry) && entry.Status != CoverageStatus.Reviewed)
                files.Add(entry.What);
        }

        return files.Count;
    }

    private static string UnstagedLine(int files)
    {
        return files <= 1 ? "Changes in 1 file are not staged, so they are not part of this review." : $"Changes in {files} files are not staged, so they are not part of this review.";
    }

    /// <summary>
    /// The verdict of a folder review: it counts what was already in the code and refuses nothing. With a rule chosen it counts that
    /// rule's findings alone and carries the filter piece.
    /// </summary>
    public VerdictViewModel DescribeFolder(FolderVerdictRequest request)
    {
        var result = request.Result;
        var filesShown = request.FilesShown;
        var chosenRule = request.ChosenRule;
        var findings = ReviewFindings.ForRule(result.Findings, chosenRule);
        var block = ReviewFindings.BlockingCount(findings);
        var warn = findings.Count - block;
        var facts = Facts(new ReviewFactsRequest
        {
            Result = result,
            FilesWithFindings = filesShown,
            FilesOfRule = chosenRule == null ? null : filesShown,
            Kind = ReviewKind.Folder
        });
        var tail = "in " + request.Label;
        var counts = new List<CountPieceViewModel>();

        if(result.Outcome == ReviewOutcome.Incomplete)
        {
            counts.Add(new CountPieceViewModel("The review could not finish. Fix what is listed below, then review again.", CountPieceKind.Plain));
            return new VerdictViewModel(new VerdictParts
            {
                Kind = VerdictKind.Incomplete,
                Heading = "Review incomplete",
                Lead = string.Empty,
                Counts = counts,
                Facts = facts
            });
        }

        if(findings.Count == 0)
        {
            return new VerdictViewModel(new VerdictParts
            {
                Kind = VerdictKind.FolderClean,
                Heading = "No findings",
                Lead = string.Empty,
                Counts = counts,
                Facts = facts
            })
            {
                HeadingTail = tail
            };
        }

        if(block > 0)
            counts.Add(new CountPieceViewModel(block == 1 ? "1 would block a push" : $"{block} would block a push", CountPieceKind.Block));

        AddWarnings(counts, warn, "would only warn", "would only warn");
        if(chosenRule != null)
            counts.Add(new CountPieceViewModel(chosenRule, CountPieceKind.Filter) { Clear = request.ClearRule, ClearName = $"Show all {result.Findings.Count} findings" });

        var heading = findings.Count == 1 ? "1 finding" : $"{findings.Count} findings";

        return new VerdictViewModel(new VerdictParts
        {
            Kind = VerdictKind.FolderFindings,
            Heading = heading,
            Lead = string.Empty,
            Counts = counts,
            Facts = facts
        })
        {
            HeadingTail = tail
        };
    }

    private static List<ListedFile> UnstagedRows(StagedAnswer answer)
    {
        var rows = new List<ListedFile>();

        foreach(var file in answer.UnstagedFiles)
        {
            rows.Add(new ListedFile(new PathFileLine(file.Path), file.IsNew ? "new" : "changed"));
        }

        return rows;
    }

    private static int TotalLines(Dictionary<string, int> sizes)
    {
        var total = 0;

        foreach(var lines in sizes.Values)
        {
            total = checked(total + lines);
        }

        return total;
    }

    private static void AddWarnings(List<CountPieceViewModel> counts, int warn, string one, string many)
    {
        if(warn > 0)
            counts.Add(new CountPieceViewModel($"{warn} {(warn == 1 ? one : many)}", CountPieceKind.Warn));
    }

    /// <summary>
    /// The facts the body can give: how many files the review covered (and, for a folder, how many have findings), what it was of,
    /// and how long it took and when it ended. The number of commits, the number of lines and whether it was a full or a quick
    /// review are not in what the body returns.
    /// </summary>
    private List<FactViewModel> Facts(ReviewFactsRequest request)
    {
        return Facts(request, _clock.Now);
    }

    /// <summary>
    /// The facts of a result, with the time it ended at the moment given. An unstaged review says first that it read the files on
    /// disk, against the staged copy, since no commit names what it read.
    /// </summary>
    private static List<FactViewModel> Facts(ReviewFactsRequest request, DateTimeOffset now)
    {
        var isFolder = request.Kind == ReviewKind.Folder;
        var result = request.Result;
        var headCommit = request.HeadCommit;
        var facts = new List<FactViewModel>();

        if(request.Kind == ReviewKind.Unstaged)
            facts.Add(new FactViewModel("unstaged", ReviewFactsRequest.WorkingCopyFact));

        if(request.Kind == ReviewKind.Staged)
            facts.Add(headCommit.Length > 0 ? new FactViewModel("commit", "On top of commit ", headCommit) : new FactViewModel("commit", "The first commit"));

        var covered = new HashSet<string>(StringComparer.Ordinal);

        foreach(var entry in result.Coverage)
        {
            if(ReviewFileRows.IsFileEntry(result, entry))
                covered.Add(entry.What);
        }

        var files = covered.Count;

        if(isFolder)
            facts.Add(new FactViewModel("commit", "As it is in the working folder"));

        if(files > 0)
        {
            var noun = files == 1 ? "file" : "files";

            if(request.FilesOfRule.HasValue)
            {
                facts.Add(new FactViewModel("file", $"{request.FilesOfRule} of {files} files"));
            }
            else
            {
                facts.Add(new FactViewModel("file", isFolder ? $"{files} {noun}, {request.FilesWithFindings} with findings" : $"{files} {noun}"));
            }
        }

        facts.Add(TimeFact(result, now));
        return facts;
    }

    private static FactViewModel TimeFact(ReviewResult result, DateTimeOffset now)
    {
        return new FactViewModel("time", DurationText(result.Duration) + ", " + now.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture));
    }

    private static string DurationText(TimeSpan duration)
    {
        var seconds = duration.TotalSeconds;

        return seconds < SecondsWithDecimal ? seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s" : Math.Round(seconds).ToString("0", CultureInfo.InvariantCulture) + " s";
    }
}