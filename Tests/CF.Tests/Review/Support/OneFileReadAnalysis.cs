using System.Collections.Generic;
using System.IO;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Rules;

namespace CF.Tests.Review.Support;

/// <summary>
/// The C# analysis, except that the analysis of a folder answers that it read one file only: it gives back the findings of
/// that file and names it alone among the files it read. Everything else is the real analysis.
/// </summary>
internal sealed class OneFileReadAnalysis : ICodeAnalysis
{
    private readonly ICodeAnalysis _inner;
    private readonly string _fileRead;

    /// <summary>
    /// Wraps the real analysis.
    /// </summary>
    /// <param name="inner">The real analysis.</param>
    /// <param name="fileRead">The full path of the one file the analysis of a folder says it read.</param>
    public OneFileReadAnalysis(ICodeAnalysis inner, string fileRead)
    {
        _inner = inner;
        _fileRead = Path.GetFullPath(fileRead);
    }

    public string LanguageId
    {
        get { return _inner.LanguageId; }
    }

    public bool JudgesFile(string path)
    {
        return _inner.JudgesFile(path);
    }

    public string WhyNotJudgedAlone(RuleDefinition rule)
    {
        return _inner.WhyNotJudgedAlone(rule);
    }

    public bool HasCodeSwitchedBySymbols(string code)
    {
        return _inner.HasCodeSwitchedBySymbols(code);
    }

    public FolderAnalysis AnalyzeFolder(string folder, string projectFolder, IReadOnlyList<RuleDefinition> rules)
    {
        var kept = new List<Finding>();

        foreach(var finding in _inner.AnalyzeFolder(folder, projectFolder, rules).Findings)
        {
            if(string.CompareOrdinal(Path.GetFullPath(finding.File), _fileRead) == 0)
                kept.Add(finding);
        }

        return new FolderAnalysis(kept, new string[] { _fileRead });
    }

    public IReadOnlyList<Finding> AnalyzeFile(string file, string projectFolder, IReadOnlyList<RuleDefinition> rules)
    {
        return _inner.AnalyzeFile(file, projectFolder, rules);
    }

    public IReadOnlyList<Finding> AnalyzeFragment(string code, IReadOnlyList<RuleDefinition> rules)
    {
        return _inner.AnalyzeFragment(code, rules);
    }

    public IReadOnlyList<ArtifactVerdict> JudgeFragment(string code, RuleDefinition rule)
    {
        return _inner.JudgeFragment(code, rule);
    }

    public IReadOnlyList<ArtifactVerdict> JudgeFile(string file, string projectFolder, RuleDefinition rule)
    {
        return _inner.JudgeFile(file, projectFolder, rule);
    }

    public bool CanFix(RuleDefinition rule)
    {
        return _inner.CanFix(rule);
    }

    public bool NeedsProjectFolder(RuleDefinition rule)
    {
        return _inner.NeedsProjectFolder(rule);
    }

    public FixedCode FixFile(CodeToFix code, RuleDefinition rule)
    {
        return _inner.FixFile(code, rule);
    }
}