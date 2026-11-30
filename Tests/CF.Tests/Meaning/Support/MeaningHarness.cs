using System;
using System.Collections.Generic;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Structure;
using CF.Languages.CSharp;
using CF.Languages.CSharp.Meaning;
using CF.Tests.Toolchain.Support;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// The decisions that follow the compiler's answers: the rules about what code refers to, and the layer directions judged
/// on one tree. The answers are handed in by the test.
/// </summary>
internal sealed class MeaningHarness
{
    private readonly CSharpLanguage _csharp;
    private readonly SettingsFile _settingsFile;

    public MeaningHarness()
    {
        var fileSystem = new SystemFileSystem();

        _csharp = new CSharpLanguage(new FakeDotnet(TestPaths.Temp), fileSystem, new TestDataFolder(TestPaths.Temp));
        _settingsFile = new SettingsFile(fileSystem, new SettingsReader(new List<ILanguage> { _csharp }));
    }

    /// <summary>
    /// What the rules about meaning find in the files of the analysis, with every line counted as changed.
    /// </summary>
    public IReadOnlyList<Finding> RuleFindings(string settingsJson, MeaningAnalysis analysis)
    {
        return RuleFindings(settingsJson, new MeaningAnalysis[] { analysis });
    }

    /// <summary>
    /// The same for a tree built several ways: the files of the first build are read once, and the answers of every build
    /// are put together.
    /// </summary>
    public IReadOnlyList<Finding> RuleFindings(string settingsJson, IReadOnlyList<MeaningAnalysis> analyses)
    {
        var rules = _settingsFile.Parse(settingsJson).ActiveRules;
        var all = new MeaningAnalysis[analyses.Count];
        var run = new ReviewRun();

        for(var i = 0; i < all.Length; i++)
        {
            all[i] = analyses[i];
        }

        var applier = new MeaningApplier(new MeaningIndex(MeaningCompiler.Answers(all)));

        foreach(var source in analyses[0].Sources)
        {
            var file = new CodeFile(source.Key, _csharp.Id, source.Value);
            var artifacts = applier.Apply(file, _csharp.Reader.Read(file));
            var found = new List<Finding>();

            foreach(var rule in rules)
            {
                if(AppliesToFile(rule, file.Path))
                    found.AddRange(RuleEvaluator.Evaluate(rule, artifacts));
            }

            run.AddFindings(ReachFilter.Keep(found, WholeFile(file)));
        }

        return run.ToResult(TimeSpan.Zero).Findings;
    }

    /// <summary>
    /// The judge of the layer directions the settings declare.
    /// </summary>
    public StructureJudge Judge(string settingsJson)
    {
        return new StructureJudge(_settingsFile.Parse(settingsJson).Structure);
    }

    private bool AppliesToFile(RuleDefinition rule, string path)
    {
        return MeaningNeeds.Has(rule, _csharp) && _csharp.CanHoldArtifact(path, rule.ArtifactType) && PathFilter.Matches(rule.Paths, path);
    }

    private static ChangedFile WholeFile(CodeFile file)
    {
        return new ChangedFile
        {
            Path = file.Path,
            Language = file.Language,
            Status = ChangeStatus.Added,
            ChangedLines = new LineRange[] { LineRange.ForWholeFile() }
        };
    }
}