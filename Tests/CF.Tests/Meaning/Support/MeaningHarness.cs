using System;
using System.Collections.Generic;
using System.Linq;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Languages.CSharp;
using CF.Tests.Toolchain.Support;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// The decisions of the review that follow the compiler's answers: the rules about what code refers to, and the layer
/// directions compared between the tree before a push and the tree after it. The answers are handed in by the test.
/// </summary>
internal sealed class MeaningHarness
{
    private readonly ILanguage _csharp;
    private readonly SettingsFile _settingsFile;

    public MeaningHarness()
    {
        var fileSystem = new SystemFileSystem();

        _csharp = new CSharpLanguage(new FakeDotnet(TestPaths.Temp), fileSystem, new TestDataFolder(TestPaths.Temp));
        _settingsFile = new SettingsFile(fileSystem, new SettingsReader(new List<ILanguage> { _csharp }));
    }

    public FixedMeaningSource Before { get; } = new FixedMeaningSource();

    public FolderSnapshots Snapshots { get; } = new FolderSnapshots("/private-copy");

    /// <summary>
    /// What the rules about meaning find in the files of the analysis, with every line counted as changed.
    /// </summary>
    public IReadOnlyList<Finding> RuleFindings(string settingsJson, MeaningAnalysis analysis)
    {
        return RuleFindings(settingsJson, new[] { analysis });
    }

    /// <summary>
    /// The same for a tree built several ways: the files of the first build are read once, and the answers of every build
    /// are put together.
    /// </summary>
    public IReadOnlyList<Finding> RuleFindings(string settingsJson, IReadOnlyList<MeaningAnalysis> analyses)
    {
        var languages = new List<ILanguage> { _csharp };
        var sources = analyses[0].Sources.Select(source => ReadSource(source.Key, source.Value)).ToList();
        var run = new ReviewRun();

        MeaningRulePass.Run(_settingsFile.Parse(settingsJson).ActiveRules, sources, new[] { new LanguageAnswers(_csharp, MeaningCompiler.Answers(analyses.ToArray())) }, languages, run);

        return run.ToResult(TimeSpan.Zero).Findings;
    }

    /// <summary>
    /// The layer directions for a push whose tree after has these answers; the tree before has the answers set in
    /// <see cref="Before"/>, and is git's empty tree for a first push.
    /// </summary>
    public ReviewResult Layers(string settingsJson, MeaningAnswers after, bool isFirstPush = false)
    {
        var language = new FixedMeaningLanguage(_csharp, Before);
        var logs = new FolderLogs(TestPaths.Temp);
        var review = new StructureReview(new EmptyTreeGit(), Snapshots, logs, _settingsFile);
        var changeSet = ChangeSet.ForChanges("the push", isFirstPush ? EmptyTreeGit.EmptyTreeName : "tree-before", "tree-after", new List<ChangedFile>(), new List<string>(), string.Empty);
        var tree = new TreeUnderReview(new RepositoryLocation("/work", "/work/.git"), changeSet, "/private-copy", null);
        var run = new ReviewRun();

        review.Run(tree, _settingsFile.Parse(settingsJson), new[] { new LanguageAnswers(language, after) }, run);

        return run.ToResult(TimeSpan.Zero);
    }

    private ReadSource ReadSource(string path, string text)
    {
        var file = new CodeFile(path, _csharp.Id, text);
        var ways = new List<ReadWay> { new ReadWay(new List<FileReading>(), _csharp.Reader.Read(file)) };

        var change = new ChangedFile(file.Path, file.Language, ChangeStatus.Added, new LineRange[] { LineRange.ForWholeFile() });

        return new ReadSource(_csharp, file, ways, change);
    }
}