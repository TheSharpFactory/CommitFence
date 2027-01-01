using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using CF.Adapters.Machine;
using CF.App.Tests.Support;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Services;
using CF.Core.Texts;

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

    private static string FirstPlaceOnlySource { get; } = """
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
                if (amount > maximum) return maximum;
                return amount;
            }
        }
        """;

    private static string FirstPlaceOnlyPatch { get; } = """
        diff --git a/InvoiceTotals.cs b/InvoiceTotals.cs
        --- a/InvoiceTotals.cs
        +++ b/InvoiceTotals.cs
        @@ -3,9 +3,12 @@
         {
             public static decimal ApplyCredit(decimal amount)
             {
        -        if (amount < 0) return 0;
        +        if (amount < 0)
        +        {
        +            return 0;
        +        }
                 var maximum = 250m;
                 if (amount > maximum) return maximum;
                 return amount;
             }
         }
        """;

    private readonly FixService _apply;
    private int _previews;

    public FixReviewFixture(string scratch)
    {
        var folder = Path.Combine(scratch, "invoicing");

        Repository = new RepositoryLocation(folder, Path.Combine(folder, ".git"));
        _apply = new FixService(new SystemFileSystem(), Array.Empty<ILanguage>(), Array.Empty<ICodeAnalysis>());
    }

    /// <summary>Whether the fix leaves the second place, at line 8, as it was.</summary>
    public bool LeavesTheSecondPlace { get; init; }

    /// <summary>
    /// Whether the fix is made, as the fix service makes it, from the file as it is on disk now: the first place is fixed, and the second
    /// is left as it was at the line it stands on in that file.
    /// </summary>
    public bool ReadsTheFileOnDisk { get; init; }

    public RepositoryLocation Repository { get; }

    public static RuleDefinition BracesRule { get; } = new RuleDefinition
    {
        Id = "IDE0011",
        Language = "csharp",
        ArtifactType = "if-statement",
        Severity = Severity.Block,
        Title = "Add braces",
        Where = Array.Empty<RuleCondition>(),
        Require = new RuleCondition[] { new RuleCondition("braces", Comparison.Is, new PropertyValue[] { PropertyValue.FromBoolean(true) }) },
        Forbid = false,
        Paths = Array.Empty<string>(),
        Enabled = true
    };

    /// <summary>A code rule of the team that <see cref="CanFix"/> refuses: its finding is reported with its definition, and no fix.</summary>
    public static RuleDefinition RuleWithNoFix { get; } = new RuleDefinition
    {
        Id = "TEAM002",
        Language = "csharp",
        ArtifactType = "method",
        Severity = Severity.Warn,
        Title = "Methods are documented",
        Where = Array.Empty<RuleCondition>(),
        Require = new RuleCondition[] { new RuleCondition("documented", Comparison.Is, new PropertyValue[] { PropertyValue.FromBoolean(true) }) },
        Forbid = false,
        Paths = Array.Empty<string>(),
        Enabled = true
    };

    public static byte[] AfterFirstPlaceOnly
    {
        get { return WithMark(FirstPlaceOnlySource); }
    }

    public ManualResetEventSlim Gate { get; init; }

    public int Previews
    {
        get { return Volatile.Read(ref _previews); }
    }

    public string PathToSource
    {
        get { return Path.Combine(Repository.WorkFolder, Source); }
    }

    public static byte[] Before
    {
        get { return WithMark(BeforeSource); }
    }

    public static byte[] After
    {
        get { return WithMark(AfterSource); }
    }

    /// <summary>The reviewed file with two lines of comment written above the second place, which now stands at line 10.</summary>
    public static byte[] WithLinesAboveTheSecondPlace
    {
        get { return WithMark(BeforeSource.Replace(Maximum, Maximum + CommentAboveTheSecondPlace, StringComparison.Ordinal)); }
    }

    private static string Maximum { get; } = "var maximum = 250m;\n";

    private static string CommentAboveTheSecondPlace { get; } = "        // The cap comes from the contract.\n        // It is checked again at checkout.\n";

    private static string FirstPlace { get; } = "if (amount < 0) return 0;";

    private static string FirstPlaceWithBraces { get; } = "if (amount < 0)\n        {\n            return 0;\n        }";

    private static string SecondPlace { get; } = "if (amount > maximum) return maximum;";

    public static IReadOnlyList<FileRule> FileRules { get; } =
        new FileRule[] {
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "IDE0011",
                Title = "Add braces",
                State = FileRuleState.On,
                Severity = Severity.Block,
                Line = 4
            }),
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "IDE0055",
                Title = "Fix formatting",
                State = FileRuleState.On,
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
            Source = FindingSource.CodeRule
        });
        var second = new Finding
        {
            File = Source,
            Line = 8,
            Column = 9,
            Language = "csharp",
            RuleId = "IDE0011",
            Severity = Severity.Warn,
            Message = "Add braces to this if statement.",
            Source = FindingSource.CodeRule
        };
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
            RuleId = RuleWithNoFix.Id,
            Severity = Severity.Warn,
            Message = "A method needs a documentation comment.",
            Source = FindingSource.CodeRule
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
                Source = FindingSource.CodeRule
            });

            findings.Add(other);
            run.Tree = "other tree";
            run.AddFindings(new Finding[] { first, other });
            run.ApplyPolicies(Strictness.Standard);
        }

        var reviewed = new Dictionary<Finding, ReviewedRule>();

        foreach(var finding in findings)
        {
            if(finding.RuleId == "IDE0011")
                reviewed.Add(finding, new ReviewedRule(BracesRule, null));
        }

        reviewed.Add(team, new ReviewedRule(RuleWithNoFix, null));

        return new ReviewResult
        {
            ReviewedRules = reviewed,
            Outcome = ReviewOutcome.Blocked,
            Findings = findings,
            Coverage = new Coverage[] { Samples.Reviewed(Source) },
            Skipped = Array.Empty<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.FromSeconds(1),
            Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [Source] = BeforeSource },
            Repository = Repository,
            FindingTrees = run.ToResult(TimeSpan.Zero).FindingTrees
        };
    }

    public bool CanFix(RuleDefinition rule)
    {
        return rule.Id == "IDE0011";
    }

    public FixAnswer SuggestFix(FixRequest request)
    {
        Interlocked.Increment(ref _previews);

        if(Gate != null)
            Gate.Wait();

        if(request.RuleId != "IDE0011")
            return new FixAnswer();

        if(ReadsTheFileOnDisk)
            return new FixAnswer(FromTheFileOnDisk(request));

        return new FixAnswer(LeavesTheSecondPlace ? FirstPlaceOnly(request) : BothPlaces(request));
    }

    private static Fix BothPlaces(FixRequest request)
    {
        return new Fix(Before, After)
        {
            Repository = request.Repository,
            File = request.File,
            RuleId = "IDE0011",
            Patch = Patch,
            PlacesFixed = 2,
            Changes = new string[] { "Line 6 and line 8: an if with a body on its line now has braces." }
        };
    }

    private static Fix FirstPlaceOnly(FixRequest request)
    {
        return new Fix(Before, AfterFirstPlaceOnly)
        {
            Repository = request.Repository,
            File = request.File,
            RuleId = "IDE0011",
            Patch = FirstPlaceOnlyPatch,
            PlacesFixed = 1,
            NotFixed = new PlaceNotFixed[] { new PlaceNotFixed(8, 9, "the else of this if belongs to another one") }
        };
    }

    private static Fix FromTheFileOnDisk(FixRequest request)
    {
        var path = Path.Combine(request.Repository.WorkFolder, request.File);
        var before = File.ReadAllBytes(path);
        var text = File.ReadAllText(path).ReplaceLineEndings("\n");
        var after = text.Replace(FirstPlace, FirstPlaceWithBraces, StringComparison.Ordinal);

        return new Fix(before, WithMark(after))
        {
            Repository = request.Repository,
            File = request.File,
            RuleId = "IDE0011",
            Patch = FirstPlaceOnlyPatch,
            PlacesFixed = 1,
            NotFixed = new PlaceNotFixed[] { new PlaceNotFixed(LineOf(text, SecondPlace), 9, "the else of this if belongs to another one") }
        };
    }

    private static int LineOf(string text, string code)
    {
        var remaining = text.AsSpan();
        var line = 1;

        while(remaining.Length > 0)
        {
            if(TextPieces.TakeNext(ref remaining, '\n').Trim().SequenceEqual(code))
                return line;

            line++;
        }

        return 0;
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