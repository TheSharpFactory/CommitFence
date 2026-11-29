using System;
using System.Collections.Generic;
using System.IO;
using CF.App.Shell;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Services;
using CF.Core.Texts;

namespace CF.App.Tests.Support;

/// <summary>
/// The small pieces the tests are written with: findings, reviews, an opened folder, a report of errors.
/// </summary>
internal static class Samples
{
    public static string InstallFolder { get; } = @"C:\Program Files\CommitFence";
    public static string DataFolder { get; } = @"C:\Users\dev\AppData\Local\CommitFence";
    public static readonly string InstalledVersion = new ProductInfoService().Version;

    /// <summary>The version that waits in the samples: always newer than the one installed.</summary>
    public static readonly string WaitingVersion = NextAfter(InstalledVersion);
    public static readonly DateTimeOffset Now = new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    private static string NextAfter(string version)
    {
        var parts = TextPieces.PiecesOf(version, '.');

        return $"{parts[0]}.{parts[1]}.{int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture) + 1}.0";
    }

    public static Finding Finding(FindingSample sample)
    {
        return new Finding
        {
            RuleId = sample.RuleId,
            Source = sample.Source,
            Severity = sample.Severity,
            Language = "csharp",
            File = sample.File,
            Line = sample.Line,
            Column = 1,
            Message = sample.Message
        };
    }

    public static Coverage Reviewed(string file)
    {
        return new Coverage(file, CoverageStatus.Reviewed, string.Empty);
    }

    public static Coverage NotReviewed(string file, string reason)
    {
        return new Coverage(file, CoverageStatus.Failed, reason);
    }

    public static ReviewResult Result(ResultSample sample)
    {
        return new ReviewResult
        {
            Outcome = sample.Outcome,
            Findings = sample.Findings,
            Coverage = sample.Coverage,
            Skipped = new List<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.FromSeconds(1.5),
            Sources = sample.Sources,
            TreeReviewed = sample.TreeReviewed,
            BaseTreeReviewed = sample.BaseTreeReviewed,
            CommitReviewed = sample.CommitReviewed
        };
    }

    public static OpenedFolder Folder(string path, bool insideRepository = true, string name = "invoicing")
    {
        return new OpenedFolder
        {
            FolderPath = path,
            SettingsPath = Path.Combine(path, "commitfence.json"),
            SettingsExist = File.Exists(Path.Combine(path, "commitfence.json")),
            Name = name,
            Branch = insideRepository ? "main" : null,
            InsideRepository = insideRepository
        };
    }

    /// <summary>
    /// The report the test gives, or one that writes nowhere and only describes an error to the person.
    /// </summary>
    public static ErrorReport ErrorsOrNone(ErrorReport errors)
    {
        if(errors == null)
            return new ErrorReport(null);

        return errors;
    }

    /// <summary>
    /// The push the Review screen finds in the samples: the main branch to origin, with no ref named.
    /// </summary>
    public static PushScopeAnswer PushToOrigin()
    {
        return PushScopeAnswer.Found(ReviewScope.ForPush("origin", "https://example.com/r.git", PushedRefs.None), "main", "origin");
    }

    /// <summary>
    /// A commit id as git writes one: forty hexadecimal digits.
    /// </summary>
    public static string Commit(char digit)
    {
        return new string(digit, 40);
    }
}