using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Review;
using CF.Languages.CSharp.Reader;
using CF.Tests.Review.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>What exemptions and strictness do after the review has found and placed a breach.</summary>
public sealed class ReviewPolicyTests
{
    private static string Path { get; } = "Core.cs";
    private static string AllowComment { get; } = "// commitfence:allow TEAM010: generated code";
    private static string BadIf { get; } = "if(x > 0)\n    {\n        return 1;\n    }";
    private static string SuggestedOrder { get; } = "root = true\n[*.cs]\ncsharp_preferred_modifier_order = public,static:suggestion\n";
    private static string MisorderedMethod { get; } = "static public int One()\n{\n    return 1;\n}";

    private static readonly RangeExemptionCase[] _rangeExemptionCases = new RangeExemptionCase[]
    {
        new RangeExemptionCase { Name = "same valid exemption before and after", BeforeLine = AllowComment, AfterLine = AllowComment, BadIf = BadIf, Exempted = true, MissingReason = false },
        new RangeExemptionCase { Name = "trailing colon without reason text", BeforeLine = AllowComment, AfterLine = "// commitfence:allow TEAM010:", BadIf = BadIf, Exempted = false, MissingReason = true },
        new RangeExemptionCase { Name = "exemption missing colon separator", BeforeLine = AllowComment, AfterLine = "// commitfence:allow TEAM010 no colon", BadIf = BadIf, Exempted = false, MissingReason = true },
        new RangeExemptionCase { Name = "exemption without colon before or after", BeforeLine = "// commitfence:allow TEAM010", AfterLine = "// commitfence:allow TEAM010", BadIf = BadIf, Exempted = false, MissingReason = false },
        new RangeExemptionCase { Name = "allow text inside string literal", BeforeLine = "", AfterLine = "", BadIf = "if(x > 0) { return \"commitfence:allow TEAM010: generated code\".Length; }", Exempted = false, MissingReason = false },
        new RangeExemptionCase { Name = "inline allow comment on the breaching line", BeforeLine = "", AfterLine = "", BadIf = "if(x > 0) { return 1; } " + AllowComment, Exempted = true, MissingReason = false },
        new RangeExemptionCase { Name = "allow comment placed on an unrelated earlier line", BeforeLine = "", AfterLine = "x++; " + AllowComment, BadIf = BadIf, Exempted = false, MissingReason = false }
    };

    private static readonly CSharpExemptionCase[] _csharpExemptionCases = new CSharpExemptionCase[]
    {
        new CSharpExemptionCase { Name = "line allow comment with reason", Source = "\n// commitfence:allow TEAM010: generated", Line = 2, RuleId = "TEAM010", Form = ExemptionForm.AllowComment, Reason = "generated", Count = 1 },
        new CSharpExemptionCase { Name = "block allow comment with reason", Source = "/* commitfence:allow TEAM010: generated */\n", Line = 1, RuleId = "TEAM010", Form = ExemptionForm.AllowComment, Reason = "generated", Count = 1 },
        new CSharpExemptionCase { Name = "allow comment without reason", Source = "// commitfence:allow TEAM010", Line = 1, RuleId = "TEAM010", Form = ExemptionForm.AllowComment, Reason = null, Count = 1 },
        new CSharpExemptionCase { Name = "pragma warning disable for multiple ids", Source = "\n#pragma warning disable CA1000, CA1001 // generated", Line = 2, RuleId = "CA1001", Form = ExemptionForm.Pragma, Reason = "generated", Count = 2 },
        new CSharpExemptionCase { Name = "pragma warning disable without reason", Source = "#pragma warning disable CS0168", Line = 1, RuleId = "CS0168", Form = ExemptionForm.Pragma, Reason = null, Count = 1 },
        new CSharpExemptionCase { Name = "pragma warning disable all with reason", Source = "#pragma warning disable // generated", Line = 1, RuleId = null, Form = ExemptionForm.Pragma, Reason = "generated", Count = 1 },
        new CSharpExemptionCase { Name = "pragma warning disable all without reason", Source = "#pragma warning disable", Line = 1, RuleId = null, Form = ExemptionForm.Pragma, Reason = null, Count = 1 },
        new CSharpExemptionCase { Name = "unclosed slash star token", Source = "/*/", Line = 0, RuleId = null, Form = ExemptionForm.AllowComment, Reason = null, Count = 0 },
        new CSharpExemptionCase { Name = "qualified SuppressMessage with justification", Source = "[System.Diagnostics.CodeAnalysis.SuppressMessage(\"Style\", \"IDE0001:Title\", Justification = @\"Generated\")]\nclass Core { }", Line = 1, RuleId = "IDE0001", Form = ExemptionForm.SuppressMessage, Reason = "Generated", Count = 1 },
        new CSharpExemptionCase { Name = "short SuppressMessage without justification", Source = "\n[SuppressMessage(\"Style\", \"IDE0001\")]\nclass Core { }", Line = 2, RuleId = "IDE0001", Form = ExemptionForm.SuppressMessage, Reason = null, Count = 1 }
    };

    /// <summary>
    /// The range exemption case names checked by <see cref="RangeUsesActualCommentsAndRequiresAReasonWhereTouched"/>.
    /// </summary>
    public static TheoryData<string> RangeExemptionCaseNames { get; } = NamedCases.Names(_rangeExemptionCases);

    /// <summary>
    /// The C# exemption parsing case names checked by <see cref="CSharpListsEachExemptionWithItsFormAndReason"/>.
    /// </summary>
    public static TheoryData<string> CSharpExemptionCaseNames { get; } = NamedCases.Names(_csharpExemptionCases);

    /// <summary>
    /// Range review honours only real comments on the breaching line and flags touched exemptions that lack a reason.
    /// </summary>
    /// <param name="caseName">The name of the range exemption case to run.</param>
    [Theory]
    [MemberData(nameof(RangeExemptionCaseNames))]
    public void RangeUsesActualCommentsAndRequiresAReasonWhereTouched(string caseName)
    {
        var testCase = NamedCases.Find(_rangeExemptionCases, caseName);
        var settings = ReviewSources.Settings(ReviewSources.Team010);
        var before = WithLine(testCase.BeforeLine, "if(x > 0)\n        return 1;");
        var after = WithLine(testCase.AfterLine, testCase.BadIf);

        using(var harness = new ReviewHarness())
        {
            AddChanges(harness, settings, before, after);

            var result = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("old", "new"), null);
            var command = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(testCase.Exempted ? ExitCode.Passed : ExitCode.Blocked, command.ExitCode);
            Assert.Equal(command.ExitCode, result.ExitCode);
            Assert.Equal(!testCase.Exempted, ReviewResults.HasFinding(result.Findings, "TEAM010"));
            Assert.Equal(testCase.MissingReason, ReviewResults.HasFinding(result.Findings, "ALLOW001"));

            if(testCase.MissingReason)
            {
                var invalid = ReviewResults.SingleFinding(result.Findings, "ALLOW001");

                Assert.Equal(ReviewSources.LineOf(after, "commitfence:allow"), invalid.Line);
                Assert.Equal("An exemption needs a reason", invalid.Message);
            }

            if(!testCase.Exempted)
            {
                Assert.Empty(result.ExemptedFindings);
                return;
            }

            var entry = Assert.Single(result.ExemptedFindings);

            Assert.Equal("TEAM010", entry.Finding.RuleId);
            Assert.Equal("generated code", entry.Reason);
            Assert.Equal(ReviewSources.LineOf(after, "commitfence:allow"), entry.CommentLine);
            Assert.Contains("1 finding set aside by an allow comment.", command.Output, StringComparison.Ordinal);

            using(var fixture = new RulesFixture(settings))
            {
                fixture.Write(Path, after);

                Assert.Equal(ExitCode.Passed, fixture.Commands.Run("review", "--files", Path).ExitCode);
            }
        }
    }

    /// <summary>
    /// One range judged by the real C# analysis under two presets: standard reports the .editorconfig suggestion beside the
    /// team rule's breach, quiet leaves the suggestion out, and the breach blocks under both.
    /// </summary>
    [Fact]
    public void QuietRangeLeavesOutASuggestionAndStillBlocksOnTheTeamRule()
    {
        var after = ReviewSources.Class("Core", ReviewSources.SignBad, MisorderedMethod);
        var breach = $"TEAM010 {Path}:{ReviewSources.LineOf(after, "if(x > 0)")} Block";
        var suggestion = $"IDE0036 {Path}:{ReviewSources.LineOf(after, "static public")} Warn";

        var standard = ReviewStyledRange("standard", after);
        var quiet = ReviewStyledRange("quiet", after);

        Assert.Equal(new string[] { breach, suggestion }, PlacesIn(standard));
        Assert.Equal(ExitCode.Blocked, standard.ExitCode);
        Assert.Equal(new string[] { breach }, PlacesIn(quiet));
        Assert.Equal(ExitCode.Blocked, quiet.ExitCode);
    }

    /// <summary>
    /// The C# exemption reader finds allow comments, pragmas, and SuppressMessage attributes with their lines and reasons.
    /// </summary>
    /// <param name="caseName">The name of the C# exemption case to run.</param>
    [Theory]
    [MemberData(nameof(CSharpExemptionCaseNames))]
    public void CSharpListsEachExemptionWithItsFormAndReason(string caseName)
    {
        var testCase = NamedCases.Find(_csharpExemptionCases, caseName);
        var exemptions = CSharpExemptions.Read(testCase.Source);

        Assert.Equal(testCase.Count, exemptions.Count);

        if(testCase.Count == 0)
            return;

        var exemption = SingleExemption(exemptions, testCase.RuleId);
        var expectedTarget = testCase.RuleId == null ? "all warnings" : testCase.RuleId;

        Assert.Equal(testCase.Line, exemption.Line);
        Assert.Equal(testCase.Form, exemption.Form);
        Assert.Equal(testCase.Reason, exemption.Reason);
        Assert.Equal(expectedTarget, exemption.Target);
    }

    // a range from a clean class to the given one, with the team rule, the preset and an .editorconfig that only suggests
    private static ReviewResult ReviewStyledRange(string preset, string after)
    {
        var settings = $"{{ \"strictness\": \"{preset}\", \"rules\": [{ReviewSources.Team010}] }}";
        var before = ReviewSources.Class("Core", ReviewSources.SignOk);

        using(var harness = new ReviewHarness())
        {
            harness.UseCSharp();
            harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, [".editorconfig"] = SuggestedOrder, [Path] = before });
            harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, [".editorconfig"] = SuggestedOrder, [Path] = after }, "old");
            harness.WriteCommitToWorkFolder("new");

            return harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("old", "new"), null);
        }
    }

    private static List<string> PlacesIn(ReviewResult result)
    {
        var places = new List<string>();

        foreach(var finding in result.Findings)
        {
            places.Add($"{finding.RuleId} {finding.File}:{finding.Line} {finding.Severity}");
        }

        return places;
    }

    private static SourceExemption SingleExemption(IReadOnlyList<SourceExemption> exemptions, string ruleId)
    {
        var matches = new List<SourceExemption>();

        foreach(var item in exemptions)
        {
            if(string.CompareOrdinal(item.RuleId, ruleId) == 0)
                matches.Add(item);
        }

        return Assert.Single(matches);
    }

    private static string WithLine(string additionalLine, string statement)
    {
        return ReviewSources.Class("Core", "public int Sign(int x)\n{\n    " + additionalLine + "\n    " + statement + "\n\n    return 0;\n}");
    }

    private static void AddChanges(ReviewHarness harness, string settings, string before, string after)
    {
        harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, [Path] = before });
        harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, [Path] = after }, "old");
        harness.WriteCommitToWorkFolder("new");
    }
}