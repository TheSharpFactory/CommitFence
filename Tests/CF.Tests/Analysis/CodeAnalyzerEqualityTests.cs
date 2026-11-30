using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Tests.Analysis.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks that the library reports exactly what the product reports today with no build: the same rule, severity, line,
/// column, message and reach, for the product's own files and for code written to break each family of rules about meaning.
/// </summary>
public sealed class CodeAnalyzerEqualityTests
{
    private static string[] ProductFiles { get; } =
    {
        "App/CF.App/Rules/Page/Code/VerdictLines.cs",
        "App/CF.App/Architecture/AllowNote.cs",
        "Dependencies/CF.Core/Prompts/AgentPrompt.cs",
        "Tests/CF.Tests/Review/AgentPromptTests.cs",
        "App/CF.App/Shell/ErrorNoticeViewModel.cs",
        "App/CF.Cli/Console/PlainTextReporter.cs",
        "App/CF.App/Shell/App.axaml.cs",
        "App/CF.App/Review/ReviewPaneViewModel.cs",
        "Dependencies/CF.Adapters/Git/GitRunner.cs",
        "App/CF.App/Parts/Motion.cs",
        "Dependencies/CF.Core/Structure/ModuleSelector.cs",
        "App/CF.App/Review/ReviewStates.cs",
        "App/CF.App/Review/FolderPickerViewModel.cs",
        "Dependencies/CF.Languages.CSharp/Meaning/ConstFieldFacts.cs",
        "Dependencies/CF.Languages.CSharp/Meaning/MeaningApplier.cs",
        "Tests/CF.Tests/Review/Support/ReviewSources.cs",
        "Dependencies/CF.Analysis/Catalog/Types/ConstructType.cs",
        "Tests/CF.Tests/Meaning/TupleUsageTests.cs",
        "Dependencies/CF.Core/Rules/Settings/SettingsFile.cs",
        "App/CF.App/Rules/RulesUndoViewModel.cs",
        "App/CF.App/Settings/EffectPicker.axaml.cs",
        "Dependencies/CF.Core/Rules/RuleEvaluator.cs",
        "Dependencies/CF.Analysis/Facts/CallDetails.cs",
        "App/CF.Cli/Program.cs"
    };

    // The rules a sample of each family breaks: the access of a method, of a class and of the type around a method, what a
    // switch is on, what a comparison with null compares, the member reached through this, and what a name refers to.
    private static string[] BrokenByTheSamples { get; } =
    {
        "CR25-1", "CR26-1", "CR26-2", "CR26-5", "CR04-1", "CR04-2", "CR16-2", "CR12-2", "CR03-1", "CR03-2",
        "CR15-1", "CR17-2", "CR17-3", "CR18-1", "CR27-1", "CR28-1", "TEAM012", "TEAM013"
    };

    private readonly ITestOutputHelper _output;

    /// <summary>
    /// Makes the tests with the place they write what they compared to.
    /// </summary>
    /// <param name="output">Where the counts are written.</param>
    public CodeAnalyzerEqualityTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>
    /// For each of the product's own files, every rule about C# code that a fragment answers in full gives the findings of
    /// today's path.
    /// </summary>
    [Fact]
    public void TheProductsOwnFilesGiveTheFindingsOfToday()
    {
        var rules = ProductRules.ForFragments();
        var differences = new List<string>();
        var today = 0;
        var library = 0;

        foreach(var relative in ProductFiles)
        {
            var text = File.ReadAllText(Path.Combine(ProductRules.RepositoryFolder(), relative));
            var expected = FindingLines.Sorted(TodayFindings.Of(rules, text, false));
            var found = FindingLines.Sorted(CodeAnalyzer.AnalyzeFragment(text, rules));

            today += expected.Count;
            library += found.Count;
            AddDifferences(differences, relative, expected, found);
        }

        _output.WriteLine($"{ProductFiles.Length} files, {rules.Count} rules: {today} findings today, {library} findings from the library");

        Assert.Empty(differences);
    }

    /// <summary>
    /// For code written to break the rules of each family of what the compiler says, the library finds what today's path
    /// finds, and every family is broken at least once.
    /// </summary>
    [Fact]
    public void CodeThatBreaksEachFamilyOfRulesGivesTheFindingsOfToday()
    {
        var rules = ProductRules.ForFragments();
        var samples = new string[] { ViolatingSamples.Access, ViolatingSamples.Constructs, ViolatingSamples.Uses, ViolatingSamples.Statements, ViolatingSamples.ScriptOnly };
        var differences = new List<string>();
        var broken = new HashSet<string>(StringComparer.Ordinal);
        var today = 0;
        var library = 0;

        for(var i = 0; i < samples.Length; i++)
        {
            var found = CodeAnalyzer.AnalyzeFragment(samples[i], rules);
            var expected = FindingLines.Sorted(TodayFindings.Of(rules, samples[i], true));
            var sorted = FindingLines.Sorted(found);

            today += expected.Count;
            library += sorted.Count;
            AddDifferences(differences, "sample " + i, expected, sorted);
            Assert.NotEmpty(expected);

            foreach(var finding in found)
            {
                broken.Add(finding.RuleId);
            }
        }

        _output.WriteLine($"{samples.Length} samples, {rules.Count} rules: {today} findings today, {library} findings from the library");

        Assert.Empty(differences);

        foreach(var id in BrokenByTheSamples)
        {
            Assert.True(broken.Contains(id), "no sample breaks " + id);
        }
    }

    private static void AddDifferences(List<string> differences, string where, IReadOnlyList<string> expected, IReadOnlyList<string> found)
    {
        foreach(var line in expected)
        {
            if(!Contains(found, line))
                differences.Add(where + ": only today reports " + line);
        }

        foreach(var line in found)
        {
            if(!Contains(expected, line))
                differences.Add(where + ": only the library reports " + line);
        }
    }

    private static bool Contains(IReadOnlyList<string> lines, string line)
    {
        foreach(var candidate in lines)
        {
            if(string.CompareOrdinal(candidate, line) == 0)
                return true;
        }

        return false;
    }
}