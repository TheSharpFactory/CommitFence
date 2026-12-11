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

    public ProjectContext ReadProject(string folder, IReadOnlyList<ProjectFileText> files)
    {
        return _inner.ReadProject(folder, files);
    }

    public FolderAnalysis AnalyzeFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, IReadOnlyList<RuleDefinition> rules)
    {
        var kept = new List<Finding>();

        foreach(var finding in _inner.AnalyzeFolder(folder, project, above, rules).Findings)
        {
            if(string.CompareOrdinal(Path.GetFullPath(finding.File), _fileRead) == 0)
                kept.Add(finding);
        }

        return new FolderAnalysis(kept, new string[] { _fileRead }, null);
    }

    public IReadOnlyList<Finding> AnalyzeFile(string file, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        return _inner.AnalyzeFile(file, project, rules);
    }

    public IReadOnlyList<Finding> AnalyzeFile(string file, string text, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        return _inner.AnalyzeFile(file, text, project, rules);
    }

    public IReadOnlyList<Finding> AnalyzeFragment(string code, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        return _inner.AnalyzeFragment(code, project, rules);
    }

    public IReadOnlyList<ArtifactVerdict> JudgeFragment(string code, RuleDefinition rule)
    {
        return _inner.JudgeFragment(code, rule);
    }

    public IReadOnlyList<ArtifactVerdict> JudgeFile(string file, ProjectContext project, RuleDefinition rule)
    {
        return _inner.JudgeFile(file, project, rule);
    }

    public bool CanFix(RuleDefinition rule)
    {
        return _inner.CanFix(rule);
    }

    public FixedCode FixFile(CodeToFix code, RuleDefinition rule)
    {
        return _inner.FixFile(code, rule);
    }
}