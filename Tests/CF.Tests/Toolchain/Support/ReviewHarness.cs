using System;
using System.Collections.Generic;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Languages.CSharp;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// The review of one change set, as the product runs it after git has said what changed: the real review classes and the
/// real C# plug-in, with the process, the private copy and git handed in by the test.
/// </summary>
internal sealed class ReviewHarness
{
    private readonly ChangeSetReview _review;

    public ReviewHarness(IReadOnlyList<ILanguage> languages, string dataFolder, FolderSnapshots snapshots, EmptyTreeGit git)
    {
        var fileSystem = new SystemFileSystem();
        var settingsFile = new SettingsFile(fileSystem, new SettingsReader(languages));
        var logs = new FolderLogs(dataFolder);

        _review = new ChangeSetReview(new ChangeSetReviewParts
        {
            Languages = languages,
            Snapshots = snapshots,
            Settings = new SettingsInTree(fileSystem, settingsFile, "1.0.0.0"),
            FileReviewer = new FileReviewer(fileSystem, languages, Array.Empty<ICodeAnalysis>()),
            Toolchains = new ToolchainStage(languages, logs),
            StructureReview = new StructureReview(git, snapshots, logs, settingsFile),
            Git = git
        });
    }

    /// <summary>
    /// The review with the real C# plug-in, whose process is the one given.
    /// </summary>
    public static ReviewHarness ForCSharp(IProcessRunner processRunner, string dataFolder, FolderSnapshots snapshots, EmptyTreeGit git)
    {
        var language = new CSharpLanguage(processRunner, new SystemFileSystem(), new TestDataFolder(dataFolder));

        return new ReviewHarness(new List<ILanguage> { language }, dataFolder, snapshots, git);
    }

    public static ChangedFile Changed(string path, ChangeStatus status = ChangeStatus.Modified, int firstLine = 1, int lastLine = int.MaxValue)
    {
        // Windows paths can spell the same extension with different capitalization.
        var language = path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? "csharp" : null;

        return new ChangedFile
        {
            Path = path,
            Language = language,
            Status = status,
            ChangedLines = new List<LineRange> { LineRange.ForLines(firstLine, lastLine) }
        };
    }

    public ReviewResult Review(ChangeSet changeSet)
    {
        var run = new ReviewRun();

        _review.Review(new RepositoryLocation("/work", "/work/.git"), changeSet, null, run);

        return run.ToResult(TimeSpan.Zero);
    }
}