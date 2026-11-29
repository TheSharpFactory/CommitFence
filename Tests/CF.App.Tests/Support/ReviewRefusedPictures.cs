using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CF.App.Review;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests.Support;

/// <summary>
/// The pictures of the Review screen after a push that the review refused, with its files on disk as they were reviewed, the two
/// buttons that copy a prompt, and a push whose findings come from the rules of .editorconfig in places.
/// </summary>
internal static class ReviewRefusedPictures
{
    /// <summary>
    /// The review of a push that is refused: a blocking finding and three warnings in three files.
    /// </summary>
    /// <param name="scope">What is reviewed; every scope gets the same answer.</param>
    /// <returns>A new result each time it is asked for.</returns>
    public static ReviewResult RefusedPush(ReviewScope scope)
    {
        var findings = new Finding[]
        {
            Samples.Finding(new FindingSample
            {
                File = "src/Billing/InvoiceTotals.cs",
                Line = 9,
                RuleId = "TEAM001",
                Severity = Severity.Block,
                Message = "No braces around a single-line if"
            }),
            Samples.Finding(new FindingSample
            {
                File = "src/Billing/InvoiceTotals.cs",
                Line = 5,
                RuleId = "TEAM002",
                Severity = Severity.Warn,
                Message = "Methods are documented"
            }),
            Samples.Finding(new FindingSample
            {
                File = "src/Billing/Ledger.cs",
                Line = 5,
                RuleId = "TEAM002",
                Severity = Severity.Warn,
                Message = "Methods are documented"
            }),
            Samples.Finding(new FindingSample
            {
                File = "src/Orders/OrderLine.cs",
                Line = 3,
                RuleId = "TEAM004",
                Severity = Severity.Warn,
                Message = "No partial classes"
            })
        };
        var coverage = new Coverage[] { Samples.Reviewed("src/Billing/InvoiceTotals.cs"), Samples.Reviewed("src/Billing/Ledger.cs"), Samples.Reviewed("src/Orders/OrderLine.cs"), Samples.Reviewed("src/Orders/Order.cs") };

        return Samples.Result(new ResultSample
        {
            Outcome = ReviewOutcome.Blocked,
            Findings = findings,
            Coverage = coverage,
            Sources = RefusedSources()
        });
    }

    public static async Task SaveAsync(ScreenshotSession session)
    {
        var shell = session.Shell;
        var window = session.Window;
        var host = session.Host;
        var folder = session.Folder;
        var theme = session.Theme;

        // Review, after a push the review refused, its files on disk as they were reviewed
        WriteFiles(shell.RepositoryPath, RefusedSources());
        shell.Model.ShowReview();
        await shell.Model.Review.RunCommand.ExecuteAsync(null);
        Assert.Equal(VerdictKind.Refused, shell.Model.Review.Verdict.Kind);
        host.Save(folder, $"review-{theme}-1440x900.png");

        // the same, right after a click on the two buttons that copy a prompt: both read "Copied", and at 760 wide
        var openFinding = FirstOpenFinding(shell.Model.Review);

        await openFinding.Copy.CopyCommand.ExecuteAsync(null);
        await shell.Model.Review.CopyAll.CopyCommand.ExecuteAsync(null);
        Assert.True(openFinding.Copy.IsCopied && shell.Model.Review.CopyAll.IsCopied);
        host.Pump();
        host.Save(folder, $"review-copied-{theme}-1440x900.png");
        window.Width = 760;
        host.Pump();
        host.Save(folder, $"review-copied-{theme}-760x900.png");
        window.Width = 1440;
        host.Pump();

        shell.Review.Result = ScopedPush;
        await shell.Model.Review.RunCommand.ExecuteAsync(null);

        foreach(var group in shell.Model.Review.FileGroups)
        {
            group.IsOpen = true;

            foreach(var finding in group.Findings)
            {
                finding.IsOpen = true;
            }
        }

        window.Height = 1180;
        host.Save(folder, $"review-places-{theme}-1440.png");
        window.Width = 760;
        window.Height = 1500;
        host.Save(folder, $"review-places-{theme}-760.png");
        window.Width = 1440;
        window.Height = 900;
    }

    private static FindingViewModel FirstOpenFinding(ReviewViewModel review)
    {
        foreach(var group in review.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                if(finding.IsOpen)
                    return finding;
            }
        }

        return null;
    }

    private static ReviewResult ScopedPush(ReviewScope scope)
    {
        var source = "src/Billing/InvoiceTotals.cs";
        var test = "tests/Billing/InvoiceTests.cs";
        var findings = new Finding[]
        {
            Samples.Finding(new FindingSample
            {
                File = source,
                Line = 4,
                RuleId = "IDE0055",
                Severity = Severity.Block,
                Message = "Fix formatting",
                Source = FindingSource.EditorConfig
            }),
            Samples.Finding(new FindingSample
            {
                File = test,
                Line = 4,
                RuleId = "IDE0055",
                Severity = Severity.Warn,
                Message = "Fix formatting",
                Source = FindingSource.EditorConfig
            })
        };
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [source] = "class InvoiceTotals\n{\n    public int Sum(int x, int y)\n    { return x+y; }\n}\n",
            [test] = "class InvoiceTests\n{\n    void Check()\n    { var sum=new InvoiceTotals().Sum(1, 2); }\n}\n"
        };

        return Samples.Result(new ResultSample
        {
            Outcome = ReviewOutcome.Blocked,
            Findings = findings,
            Coverage = new Coverage[] { Samples.Reviewed(source), Samples.Reviewed(test) },
            Sources = files
        });
    }

    private static Dictionary<string, string> RefusedSources()
    {
        var totals = "namespace Billing;\n\npublic sealed class InvoiceTotals\n{\n    public int Total(int[] lines)\n    {\n        var sum = 0;\n        foreach(var line in lines)\n            if(line > 0) { sum += line; }\n\n        return sum;\n    }\n}\n";

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/Billing/InvoiceTotals.cs"] = totals,
            ["src/Billing/Ledger.cs"] = "namespace Billing;\n\npublic sealed class Ledger\n{\n    public void Post(int amount)\n    {\n    }\n}\n",
            ["src/Orders/OrderLine.cs"] = "namespace Orders;\n\npublic partial class OrderLine\n{\n    public int Quantity { get; set; }\n}\n"
        };
    }

    private static void WriteFiles(string folder, Dictionary<string, string> files)
    {
        foreach(var file in files)
        {
            var path = Path.Combine(folder, file.Key.Replace('/', Path.DirectorySeparatorChar));

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, file.Value);
        }
    }
}