using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.App.Tests.Support;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Services;

namespace CF.Integration.Tests;

/// <summary>A shared preview and real file writer for command-line and headless desktop tests.</summary>
internal sealed class FixReviewFixture : IFixService
{
    public static string Source { get; } = "InvoiceTotals.cs";

    private static string BeforeSource { get; } = """
        namespace Billing;
        public static class InvoiceTotals
        {
            public static decimal ApplyCredit(decimal amount)
            {
                if (amount < 0) return 0;
                var maximum = 250m;
                if (amount > maximum) return maximum;
                return amount;
            }
        }
        """;

    private static string AfterSource { get; } = """
        namespace Billing;
        public static class InvoiceTotals
        {
            public static decimal ApplyCredit(decimal amount)
            {
                if (amount < 0)
                {
                    return 0;
                }
                var maximum = 250m;
                if (amount > maximum)
                {
                    return maximum;
                }
                return amount;
            }
        }
        """;

    private static string Patch { get; } = """
        diff --git a/InvoiceTotals.cs b/InvoiceTotals.cs
        --- a/InvoiceTotals.cs
        +++ b/InvoiceTotals.cs
        @@ -3,9 +3,15 @@
         {
             public static decimal ApplyCredit(decimal amount)
             {
        -        if (amount < 0) return 0;
        +        if (amount < 0)
        +        {
        +            return 0;
        +        }
                 var maximum = 250m;
        -        if (amount > maximum) return maximum;
        +        if (amount > maximum)
        +        {
        +            return maximum;
        +        }
                 return amount;
             }
         }
        """;

    private readonly FixService _apply;
    private readonly RepositoryLocation _repository;
    private int _previews;

    public FixReviewFixture(string scratch)
    {
        var data = new FixedDataFolder(Path.Combine(scratch, "data"));
        var folder = Path.Combine(scratch, "invoicing");

        _repository = new RepositoryLocation(folder, Path.Combine(folder, ".git"));
        _apply = new FixService(Array.Empty<Core.Code.ILanguage>(), new GitSnapshotStore(new NoProcessRunner(), data), new FileReviewLock(data), new SystemFileSystem());
    }

    public ManualResetEventSlim Gate { get; init; }

    public int Previews
    {
        get { return Volatile.Read(ref _previews); }
    }

    public string PathToSource
    {
        get { return Path.Combine(_repository.WorkFolder, Source); }
    }

    public static byte[] Before
    {
        get { return WithMark(BeforeSource); }
    }

    public static byte[] After
    {
        get { return WithMark(AfterSource); }
    }

    public static IReadOnlyList<Core.Code.FileRule> FileRules { get; } =
        new Core.Code.FileRule[] {
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "IDE0011",
                Title = "Add braces",
                State = Core.Code.FileRuleState.On,
                Severity = Severity.Block,
                Line = 4
            }),
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "IDE0055",
                Title = "Fix formatting",
                State = Core.Code.FileRuleState.On,
                Severity = Severity.Warn,
                Line = 5
            })
        };

    public ReviewResult Result(bool multipleTrees = false)
    {
        var first = Samples.Finding(new FindingSample
        {
            File = Source,
            Line = 6,
            RuleId = "IDE0011",
            Severity = Severity.Block,
            Message = "Add braces to the if statement.",
            Source = FindingSource.EditorConfig
        });
        var second = Samples.Finding(new FindingSample
        {
            File = Source,
            Line = 8,
            RuleId = "IDE0011",
            Severity = Severity.Warn,
            Message = "Add braces to this if statement.",
            Source = FindingSource.EditorConfig
        });
        var formatting = Samples.Finding(new FindingSample
        {
            File = Source,
            Line = 4,
            RuleId = "IDE0055",
            Severity = Severity.Warn,
            Message = "Fix the spacing around this declaration.",
            Source = FindingSource.EditorConfig
        });
        var team = Samples.Finding(new FindingSample
        {
            File = Source,
            Line = 4,
            RuleId = "TEAM002",
            Severity = Severity.Warn,
            Message = "A method needs a documentation comment."
        });
        var findings = new List<Finding> { first, second, formatting, team };
        var run = new ReviewRun { Tree = "tree" };

        run.AddFindings(findings);
        run.ApplyPolicies(Strictness.Standard);

        if(multipleTrees)
        {
            var other = Samples.Finding(new FindingSample
            {
                File = Source,
                Line = 10,
                RuleId = "IDE0011",
                Severity = Severity.Warn,
                Message = "Add braces on the other ref.",
                Source = FindingSource.EditorConfig
            });

            findings.Add(other);
            run.Tree = "other tree";
            run.AddFindings(new Finding[] { first, other });
            run.ApplyPolicies(Strictness.Standard);
        }

        return new ReviewResult
        {
            Outcome = ReviewOutcome.Blocked,
            Findings = findings,
            Coverage = new Coverage[] { Samples.Reviewed(Source) },
            Skipped = Array.Empty<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.FromSeconds(1),
            Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [Source] = BeforeSource },
            Repository = _repository,
            FindingTrees = run.ToResult(TimeSpan.Zero).FindingTrees
        };
    }

    public FixAnswer SuggestFix(FixRequest request)
    {
        Interlocked.Increment(ref _previews);

        if(Gate != null)
            Gate.Wait();

        return request.Finding.RuleId == "IDE0011"
            ? new FixAnswer(new Fix(Before, After)
            {
                Repository = request.Repository,
                File = Source,
                RuleId = "IDE0011",
                Patch = Patch
            })
            : new FixAnswer();
    }

    public FixApplied ApplyFix(Fix fix)
    {
        return _apply.ApplyFix(fix);
    }

    private static byte[] WithMark(string text)
    {
        var preamble = Encoding.UTF8.Preamble;
        var body = Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\r\n"));
        var marked = new byte[preamble.Length + body.Length];

        preamble.CopyTo(marked);
        body.CopyTo(marked, preamble.Length);

        return marked;
    }
}