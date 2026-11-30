using System;
using System.Collections.Generic;
using CF.Adapters.Machine;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Languages.CSharp;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Reader;
using CF.Tests.Toolchain.Support;

namespace CF.Tests.Analysis.Support;

/// <summary>
/// What the product reports today for the code of one file with no build: the syntax read by the reader, the meaning
/// from the fact lines of the analysis, the rules that need no meaning judged on the syntax and the others on the
/// artifacts with meaning, and a finding that repeats reported once. It is the reference the library is compared with.
/// </summary>
internal static class TodayFindings
{
    private static string FileName { get; } = "Sample.cs";

    private static string LanguageId { get; } = "csharp";

    /// <summary>The findings of the rules on the code, as the hook reports them; the paths of the rules are not applied.</summary>
    /// <param name="rules">The rules.</param>
    /// <param name="text">The code.</param>
    /// <param name="isPiece">Whether the code may be statements or one member on their own, which the reader then reads as a script.</param>
    /// <returns>The findings, each once.</returns>
    public static IReadOnlyList<Finding> Of(IReadOnlyList<RuleDefinition> rules, string text, bool isPiece)
    {
        var language = new CSharpLanguage(new FakeDotnet(TestPaths.Temp), new SystemFileSystem(), new TestDataFolder(TestPaths.Temp));
        var file = new CodeFile(FileName, LanguageId, text);
        var reader = new CSharpCodeReader();
        var syntax = isPiece ? reader.ReadPiece(file) : reader.Read(file);
        var answers = FragmentMeaning.Of(new CodeFile[] { file });
        var meaning = new MeaningApplier(new MeaningIndex(answers)).Apply(file, syntax);
        var plain = new List<RuleDefinition>();
        var needing = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(MeaningNeeds.Has(rule, language))
            {
                needing.Add(rule.WithoutPaths());
            }
            else
            {
                plain.Add(rule.WithoutPaths());
            }
        }

        var findings = SyntaxRules.Evaluate(plain, language, syntax);

        foreach(var rule in needing)
        {
            findings.AddRange(RuleEvaluator.Evaluate(rule, meaning));
        }

        return Once(findings);
    }

    private static List<Finding> Once(List<Finding> findings)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var reported = new List<Finding>();

        foreach(var finding in findings)
        {
            if(seen.Add(FindingLines.Describe(finding)))
                reported.Add(finding);
        }

        return reported;
    }
}